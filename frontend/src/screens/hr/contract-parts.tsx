"use client";

import { useQuery } from "@tanstack/react-query";
import { useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { QueryState } from "@/components/query-state";
import {
  Alert,
  Badge,
  Button,
  type Column,
  DataTable,
  EmptyState,
  Field,
  Input,
  Select,
  Textarea,
  type Tone,
  toast,
} from "@/components/ui";
import { useCan } from "@/components/workspace/workspace";
import {
  contractsApi,
  type StaffContract,
  type StaffContractKind,
  type StaffContractState,
} from "@/lib/api/hr/contracts";
import type { Employee } from "@/lib/api/hr/payroll";
import { addDays, formatDate, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { orNull } from "@/lib/text";
import { SignedCopies } from "./contract-files";
import { EmployeeSelect } from "./leave-parts";
import { NoticeDialog } from "./leaving-parts";
import { CancelDialog } from "./reason-dialog";
import { refresh } from "./shared";

const kinds: StaffContractKind[] = ["Permanent", "FixedTerm", "Casual", "Internship"];
const tones: Record<StaffContractState, Tone> = {
  Coming: "primary",
  Running: "success",
  Ended: "neutral",
  Replaced: "neutral",
  Cancelled: "neutral",
};

export function ContractBadge({ contract: c }: { contract: StaffContract }) {
  return c.stillHere ? (
    <Badge tone="warning">{msg("hr.contract.stillHere")}</Badge>
  ) : (
    <Badge tone={tones[c.state]}>{msg(`hr.contract.state.${c.state}`)}</Badge>
  );
}

/** On probation, and nobody said yet how it went. */
export const onProbation = (c: StaffContract) =>
  c.isLatest && c.probationEndsOn !== null && c.confirmedOn === null;

export const contractColumns: Column<StaffContract>[] = [
  {
    id: "kind",
    accessorFn: (c) => msg(`hr.contract.kind.${c.kind}`),
    header: msg("hr.contract.kind"),
  },
  {
    accessorKey: "startsOn",
    header: msg("hr.contract.from"),
    cell: ({ row }) => formatDate(row.original.startsOn),
  },
  {
    accessorKey: "lastDay",
    header: msg("hr.contract.to"),
    cell: ({ row: { original: c } }) => (c.lastDay ? formatDate(c.lastDay) : msg("hr.contract.open")),
  },
  {
    id: "probation",
    accessorFn: (c) => c.probationEndsOn ?? "",
    header: msg("hr.contract.probation"),
    cell: ({ row: { original: c } }) =>
      c.confirmedOn
        ? msg("hr.contract.passed", { date: formatDate(c.confirmedOn) })
        : c.probationEndsOn && msg("hr.contract.until", { date: formatDate(c.probationEndsOn) }),
  },
  {
    id: "state",
    accessorFn: (c) => msg(`hr.contract.state.${c.state}`),
    header: msg("ledger.col.status"),
    cell: ({ row }) => <ContractBadge contract={row.original} />,
  },
];

/** Enters a contract, changes the last one (`contract`), or makes the one after it (`after`). */
export function ContractDialog({
  contract,
  after,
  employee,
  onClose,
}: {
  contract?: StaffContract;
  after?: StaffContract;
  /** Leave out to choose one. */
  employee?: Pick<Employee, "code" | "name" | "hireDate">;
  onClose: () => void;
}) {
  const [form, setForm] = useState({
    employee: employee?.code ?? "",
    kind: contract?.kind ?? after?.kind ?? ("Permanent" as StaffContractKind),
    startsOn:
      contract?.startsOn ??
      (after ? (after.lastDay ? addDays(after.lastDay, 1) : today()) : (employee?.hireDate ?? today())),
    endsOn: contract?.endsOn ?? "",
    probation: contract?.probationEndsOn ?? "",
    note: contract?.note ?? "",
  });
  const set = (patch: Partial<typeof form>) => setForm((f) => ({ ...f, ...patch }));
  const ends = form.kind !== "Permanent";
  const terms = {
    kind: form.kind,
    startsOn: form.startsOn,
    endsOn: ends ? orNull(form.endsOn) : null,
    probationEndsOn: orNull(form.probation),
    note: orNull(form.note),
  };
  const title = contract
    ? msg("party.edit", { name: contract.number })
    : msg(after ? "hr.contract.next" : "hr.contract.new");
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={title}
      description={after ? msg("hr.contract.nextBody", { number: after.number }) : employee?.name}
      submitLabel={msg("hr.contract.save")}
      disabled={!form.employee || !form.startsOn || (ends && !form.endsOn)}
      action={() =>
        contract
          ? contractsApi.change(contract.id, terms)
          : contractsApi.add({ ...terms, employeeCode: form.employee })
      }
      refresh={refresh}
      onDone={(c) => toast.success(msg("party.saved", { name: c.number }))}
    >
      {!employee && (
        <Field label={msg("hr.employee.one")} required>
          <EmployeeSelect value={form.employee} onChange={(code) => set({ employee: code })} />
        </Field>
      )}
      <Field label={msg("hr.contract.kind")} required>
        <Select value={form.kind} onChange={(e) => set({ kind: e.target.value as StaffContractKind })}>
          {kinds.map((k) => (
            <option key={k} value={k}>
              {msg(`hr.contract.kind.${k}`)}
            </option>
          ))}
        </Select>
      </Field>
      <div className="grid gap-4 sm:grid-cols-2">
        <Field label={msg("hr.contract.from")} required>
          <Input type="date" value={form.startsOn} onChange={(e) => set({ startsOn: e.target.value })} />
        </Field>
        {ends && (
          <Field label={msg("hr.contract.to")} required>
            <Input
              type="date"
              min={form.startsOn}
              value={form.endsOn}
              onChange={(e) => set({ endsOn: e.target.value })}
            />
          </Field>
        )}
        <Field label={msg("hr.contract.probationEnds")} hint={msg("hr.contract.probationHint")}>
          <Input
            type="date"
            min={form.startsOn}
            value={form.probation}
            onChange={(e) => set({ probation: e.target.value })}
          />
        </Field>
      </div>
      <Field label={msg("hr.leaving.note")} hint={msg("hr.contract.noteHint")}>
        <Textarea value={form.note} maxLength={500} onChange={(e) => set({ note: e.target.value })} />
      </Field>
    </ActionDialog>
  );
}

function ConfirmDialog({ contract, onClose }: { contract: StaffContract; onClose: () => void }) {
  const [on, setOn] = useState([contract.probationEndsOn ?? "", today()].sort()[0] ?? "");
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("hr.contract.confirmTitle", { name: contract.employeeName })}
      description={msg("hr.contract.confirmBody")}
      submitLabel={msg("hr.contract.confirm")}
      disabled={!on}
      action={() => contractsApi.confirm(contract.id, on)}
      refresh={refresh}
      onDone={(c) => toast.success(msg("party.saved", { name: c.number }))}
    >
      <Field label={msg("hr.contract.confirmedOn")} required>
        <Input
          type="date"
          min={contract.startsOn}
          max={today()}
          value={on}
          onChange={(e) => setOn(e.target.value)}
        />
      </Field>
    </ActionDialog>
  );
}

type Doing = "add" | "change" | "confirm" | "cancel" | "leave";

const own: Column<StaffContract>[] = [
  { accessorKey: "number", header: msg("ledger.col.number"), meta: { primary: true } },
  ...contractColumns,
  { accessorKey: "note", header: msg("hr.leaving.note") },
];

/** On the page of an employee: their contracts, newest first, and what to do with the last one. */
export function ContractsTab({ employee }: { employee: Employee }) {
  const canEdit = useCan("hr.employees.edit");
  const canLeave = useCan("hr.leaving.manage");
  const [doing, setDoing] = useState<Doing | null>(null);
  const close = () => setDoing(null);
  const contracts = useQuery({
    queryKey: ["hr", "contracts", employee.code],
    queryFn: () => contractsApi.of(employee.code),
  });
  return (
    <QueryState query={contracts}>
      {({ contracts: rows }) => {
        const last = rows.find((c) => c.isLatest);
        const probation = last && onProbation(last);
        return (
          <div className="space-y-4">
            {last?.stillHere && (
              <Alert tone="warning">
                {msg("hr.contract.stillHereBody", { date: formatDate(last.lastDay ?? "") })}
              </Alert>
            )}
            <DataTable
              label={msg("menu.hr.contracts")}
              columns={own}
              rows={rows}
              rowId={(c) => c.id}
              searchable={false}
              toolbar={
                <>
                  {last?.stillHere && canLeave && !employee.hasGivenNotice && (
                    <Button variant="secondary" onClick={() => setDoing("leave")}>
                      {msg("hr.contract.letGo")}
                    </Button>
                  )}
                  {canEdit && last && (
                    <>
                      <Button variant="secondary" onClick={() => setDoing("cancel")}>
                        {msg("hr.contract.cancel")}
                      </Button>
                      <Button variant="secondary" onClick={() => setDoing("change")}>
                        {msg("hr.contract.change")}
                      </Button>
                      {probation && (
                        <Button variant="secondary" onClick={() => setDoing("confirm")}>
                          {msg("hr.contract.confirm")}
                        </Button>
                      )}
                    </>
                  )}
                  {canEdit && (
                    <Button variant="secondary" onClick={() => setDoing("add")}>
                      {msg(last ? "hr.contract.renew" : "hr.contract.new")}
                    </Button>
                  )}
                </>
              }
              empty={<EmptyState title={msg("hr.contract.none")} />}
            />
            {rows.length > 0 && <SignedCopies contracts={rows} />}
            {doing === "add" && <ContractDialog employee={employee} after={last} onClose={close} />}
            {doing === "change" && <ContractDialog employee={employee} contract={last} onClose={close} />}
            {doing === "confirm" && last && <ConfirmDialog contract={last} onClose={close} />}
            {doing === "leave" && (
              <NoticeDialog
                employeeCode={employee.code}
                reason="ContractEnded"
                lastDay={last?.lastDay ?? ""}
                onClose={close}
              />
            )}
            {doing === "cancel" && last && (
              <CancelDialog
                number={last.number}
                description={msg("hr.contract.cancelBody")}
                action={(reason) => contractsApi.cancel(last.id, reason)}
                onClose={close}
              />
            )}
          </div>
        );
      }}
    </QueryState>
  );
}
