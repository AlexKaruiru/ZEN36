"use client";

import { useQuery } from "@tanstack/react-query";
import { useEffect, useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { QueryState } from "@/components/query-state";
import {
  Alert,
  AmountInput,
  Badge,
  Button,
  Card,
  CardBody,
  type Column,
  DataTable,
  EmptyState,
  Facts,
  Field,
  Input,
  PageHeader,
  Section,
  Select,
  StatusBadge,
  Textarea,
  toast,
} from "@/components/ui";
import { ScreenLink, useCan, useScreenTab, useWorkspace } from "@/components/workspace/workspace";
import { type ClearanceItem, type ClearanceState, type Leaving, leavingApi } from "@/lib/api/hr/leaving";
import { formatDate, formatDateTime, formatMoney, formatMonth, parseAmount, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { orNull } from "@/lib/text";
import { CheckDialog, LeavingBadge, NoticeDialog } from "./leaving-parts";
import { paths, refresh } from "./shared";

export default function LeavingScreen() {
  const id = useScreenTab().params.id ?? "";
  const leaving = useQuery({ queryKey: ["hr", "leaving-one", id], queryFn: () => leavingApi.get(id) });
  return <QueryState query={leaving}>{(l) => <LeavingPage leaving={l} />}</QueryState>;
}

type Doing = "change" | "withdraw" | "clear" | "pay" | "add" | ClearanceItem;

function LeavingPage({ leaving }: { leaving: Leaving }) {
  const { setTitle } = useScreenTab();
  useEffect(() => setTitle(leaving.employeeName), [setTitle, leaving.employeeName]);
  const manages = useCan("hr.leaving.manage");
  const clears = useCan("hr.leaving.clear");
  const pays = useCan("hr.payroll.run");
  const [doing, setDoing] = useState<Doing | null>(null);
  const close = () => setDoing(null);
  const active = leaving.state === "Serving" || leaving.state === "Clearing";
  const ready = leaving.lastDay <= today() && leaving.items.every((i) => i.state !== "Open");
  const months = leaving.toPay.map(formatMonth).join(", ");
  return (
    <>
      <PageHeader
        title={
          <span className="flex items-center gap-3">
            {leaving.employeeName}
            <LeavingBadge state={leaving.state} />
          </span>
        }
        description={leaving.number}
        actions={
          <>
            {active && manages && (
              <>
                <Button variant="secondary" onClick={() => setDoing("withdraw")}>
                  {msg("hr.leaving.withdraw")}
                </Button>
                <Button variant="secondary" onClick={() => setDoing("change")}>
                  {msg("common.edit")}
                </Button>
              </>
            )}
            {active && clears && (
              <Button disabled={!ready} onClick={() => setDoing("clear")}>
                {msg("hr.leaving.clear")}
              </Button>
            )}
            {pays && leaving.toPay.length > 0 && (
              <Button onClick={() => setDoing("pay")}>{msg("hr.leaving.finalPay")}</Button>
            )}
          </>
        }
      />
      <div className="space-y-6">
        {active && <Alert>{msg(leaving.holdFrom ? "hr.leaving.held" : "hr.leaving.notHeld")}</Alert>}
        {leaving.toPay.length > 0 && <Alert>{msg("hr.leaving.toPay", { months })}</Alert>}
        {leaving.owed > 0 && (
          <Alert tone="warning">{msg("hr.leaving.owed", { amount: formatMoney(leaving.owed) })}</Alert>
        )}
        <Card>
          <CardBody>
            <Facts
              items={[
                {
                  label: msg("hr.staffNo"),
                  value: (
                    <ScreenLink
                      className="text-primary underline"
                      href={`${paths.employees}/${encodeURIComponent(leaving.employeeCode)}`}
                    >
                      {leaving.employeeCode}
                    </ScreenLink>
                  ),
                },
                { label: msg("hr.leaving.reason"), value: msg(`hr.leaving.reason.${leaving.reason}`) },
                { label: msg("hr.leaving.noticeOn"), value: formatDate(leaving.noticeOn) },
                { label: msg("hr.lastDay"), value: formatDate(leaving.lastDay) },
                {
                  label: msg("hr.leaving.holdFrom"),
                  value: leaving.holdFrom && formatMonth(leaving.holdFrom),
                },
                { label: msg("hr.leaving.note"), value: leaving.note, wide: true },
                { label: msg("hr.leaving.clearedBy"), value: leaving.clearedBy },
                {
                  label: msg("hr.leaving.clearedAt"),
                  value: leaving.clearedAt && formatDateTime(leaving.clearedAt),
                },
                { label: msg("hr.leaving.withdrawnBy"), value: leaving.withdrawnBy },
                { label: msg("hr.leaving.withdrawReason"), value: leaving.withdrawReason, wide: true },
              ]}
            />
          </CardBody>
        </Card>
        <Clearance leaving={leaving} canDecide={active && clears} canAdd={active && (clears || manages)}>
          {setDoing}
        </Clearance>
        {leaving.finalRuns.length > 0 && <FinalRuns runs={leaving.finalRuns} />}
      </div>
      {doing === "change" && <NoticeDialog leaving={leaving} onClose={close} />}
      {doing === "withdraw" && <WithdrawDialog leaving={leaving} onClose={close} />}
      {doing === "add" && (
        <CheckDialog
          title={msg("hr.clearance.add")}
          save={(item) => leavingApi.addItem(leaving.id, item)}
          onClose={close}
        />
      )}
      {doing === "clear" && (
        <ActionDialog
          open
          onClose={close}
          title={msg("hr.leaving.clearTitle", { name: leaving.employeeName })}
          description={msg("hr.leaving.clearBody", { amount: formatMoney(leaving.chargesTotal) })}
          submitLabel={msg("hr.leaving.clear")}
          action={() => leavingApi.clear(leaving.id)}
          refresh={refresh}
          onDone={(l) => toast.success(msg("party.saved", { name: l.number }))}
        />
      )}
      {doing === "pay" && <FinalPayDialog leaving={leaving} months={months} onClose={close} />}
      {doing !== null && typeof doing === "object" && (
        <DecideDialog leavingId={leaving.id} item={doing} onClose={close} />
      )}
    </>
  );
}

const tones = { Open: "warning", Done: "success", Charged: "danger" } as const;

const itemColumns: Column<ClearanceItem>[] = [
  { accessorKey: "name", header: msg("hr.clearance.name"), meta: { primary: true } },
  { accessorKey: "area", header: msg("hr.clearance.area") },
  {
    id: "state",
    accessorFn: (i) => msg(`hr.clearance.state.${i.state}`),
    header: msg("ledger.col.status"),
    cell: ({ row: { original: i } }) => (
      <Badge tone={tones[i.state]}>{msg(`hr.clearance.state.${i.state}`)}</Badge>
    ),
  },
  {
    accessorKey: "amount",
    header: msg("hr.clearance.amount"),
    meta: { numeric: true },
    cell: ({ row }) => (row.original.amount ? formatMoney(row.original.amount) : ""),
  },
  { accessorKey: "note", header: msg("hr.leaving.note") },
  { accessorKey: "decidedBy", header: msg("hr.clearance.by") },
];

function Clearance({
  leaving,
  canDecide,
  canAdd,
  children: setDoing,
}: {
  leaving: Leaving;
  canDecide: boolean;
  canAdd: boolean;
  children: (doing: Doing) => void;
}) {
  return (
    <Section title={msg("hr.clearance")}>
      <DataTable
        label={msg("hr.clearance")}
        columns={itemColumns}
        rows={leaving.items}
        rowId={(i) => i.id}
        onRowClick={canDecide ? setDoing : undefined}
        searchable={false}
        toolbar={
          canAdd && (
            <Button variant="secondary" onClick={() => setDoing("add")}>
              {msg("hr.clearance.add")}
            </Button>
          )
        }
        empty={<EmptyState title={msg("hr.clearance.none")} />}
      />
    </Section>
  );
}

const states: ClearanceState[] = ["Done", "Charged", "Open"];

function DecideDialog({
  leavingId,
  item,
  onClose,
}: {
  leavingId: string;
  item: ClearanceItem;
  onClose: () => void;
}) {
  const [state, setState] = useState<ClearanceState>(item.state === "Open" ? "Done" : item.state);
  const [amount, setAmount] = useState(item.amount ? String(item.amount) : "");
  const [note, setNote] = useState(item.note ?? "");
  const charged = state === "Charged";
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={item.name}
      description={item.area}
      submitLabel={msg("common.save")}
      action={() =>
        leavingApi.decide(leavingId, item.id, {
          state,
          amount: charged ? parseAmount(amount) : null,
          note: orNull(note),
        })
      }
      refresh={refresh}
    >
      <Field label={msg("ledger.col.status")} required>
        <Select value={state} onChange={(e) => setState(e.target.value as ClearanceState)}>
          {states.map((s) => (
            <option key={s} value={s}>
              {msg(`hr.clearance.state.${s}`)}
            </option>
          ))}
        </Select>
      </Field>
      {charged && (
        <Field label={msg("hr.clearance.amount")} required hint={msg("hr.clearance.amountHint")}>
          <AmountInput value={amount} onChange={(e) => setAmount(e.target.value)} />
        </Field>
      )}
      <Field label={msg("hr.leaving.note")}>
        <Textarea value={note} maxLength={500} onChange={(e) => setNote(e.target.value)} />
      </Field>
    </ActionDialog>
  );
}

function WithdrawDialog({ leaving, onClose }: { leaving: Leaving; onClose: () => void }) {
  const [reason, setReason] = useState("");
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("hr.leaving.withdrawTitle", { name: leaving.employeeName })}
      description={msg("hr.leaving.withdrawBody")}
      submitLabel={msg("hr.leaving.withdraw")}
      action={() => leavingApi.withdraw(leaving.id, reason.trim())}
      refresh={refresh}
      onDone={(l) => toast.success(msg("party.saved", { name: l.number }))}
    >
      <Field label={msg("hr.leaving.withdrawReason")} required>
        <Textarea value={reason} maxLength={500} onChange={(e) => setReason(e.target.value)} />
      </Field>
    </ActionDialog>
  );
}

function FinalPayDialog({
  leaving,
  months,
  onClose,
}: {
  leaving: Leaving;
  months: string;
  onClose: () => void;
}) {
  const last = leaving.toPay.at(-1) ?? "";
  const [payDate, setPayDate] = useState([last, today()].sort()[1] ?? "");
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("hr.leaving.finalPay")}
      description={msg("hr.leaving.finalPayBody", { months })}
      submitLabel={msg("hr.leaving.finalPay")}
      action={() => leavingApi.finalPay(leaving.id, payDate)}
      refresh={[...refresh, ["ledger"]]}
      onDone={() => toast.success(msg("hr.leaving.finalPayMade"))}
    >
      <Field label={msg("pay.payDate")} required>
        <Input type="date" min={last} value={payDate} onChange={(e) => setPayDate(e.target.value)} />
      </Field>
    </ActionDialog>
  );
}

type Run = Leaving["finalRuns"][number];

const runColumns: Column<Run>[] = [
  {
    accessorKey: "period",
    header: msg("asset.month"),
    meta: { primary: true },
    cell: ({ row }) => formatMonth(row.original.period),
  },
  { accessorKey: "number", header: msg("ledger.col.number") },
  {
    accessorKey: "net",
    header: msg("pay.net"),
    meta: { numeric: true },
    cell: ({ row }) => formatMoney(row.original.net),
  },
  {
    accessorKey: "status",
    header: msg("ledger.col.status"),
    cell: ({ row }) => <StatusBadge status={row.original.status} />,
  },
];

function FinalRuns({ runs }: { runs: Run[] }) {
  const { open } = useWorkspace();
  const seesPay = useCan("hr.payroll.view");
  return (
    <Section title={msg("hr.leaving.finalPay")}>
      <DataTable
        label={msg("hr.leaving.finalPay")}
        columns={runColumns}
        rows={runs}
        rowId={(r) => r.id}
        onRowClick={seesPay ? (r) => open(`${paths.runs}/${r.id}`) : undefined}
        searchable={false}
      />
    </Section>
  );
}
