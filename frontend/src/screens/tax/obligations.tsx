"use client";

import { Plus } from "lucide-react";
import { useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { ActiveBadge } from "@/components/active-status";
import { QueryState } from "@/components/query-state";
import {
  AmountInput,
  Button,
  Checkbox,
  type Column,
  DataTable,
  EmptyState,
  Field,
  Input,
  MonthInput,
  PageHeader,
  Select,
  toast,
} from "@/components/ui";
import { useCan } from "@/components/workspace/workspace";
import { type Obligation, type ObligationKind, taxApi } from "@/lib/api/tax/tax";
import { addDays, formatMonth, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { refresh, useObligations } from "./shared";

const columns: Column<Obligation>[] = [
  { accessorKey: "name", header: msg("ledger.col.name"), meta: { primary: true } },
  { accessorKey: "code", header: msg("ledger.col.code") },
  { id: "kind", accessorFn: (o) => msg(`filing.kind.${o.kind}`), header: msg("filing.workedOut") },
  {
    accessorKey: "dueDay",
    header: msg("filing.dueDay"),
    meta: { numeric: true },
  },
  {
    id: "startsOn",
    accessorFn: (o) => (o.startsOn ? formatMonth(o.startsOn) : msg("filing.always")),
    header: msg("filing.startsOn"),
  },
  {
    accessorKey: "isActive",
    header: msg("ledger.col.status"),
    cell: ({ row }) => <ActiveBadge isActive={row.original.isActive} />,
  },
];

/** The month whose returns are due now: last month. */
export const lastMonth = () => `${addDays(`${today().slice(0, 7)}-01`, -1).slice(0, 7)}-01`;

export default function ObligationsScreen() {
  const canManage = useCan("tax.manage");
  const obligations = useObligations();
  const [editing, setEditing] = useState<Obligation | "new" | "kenya" | null>(null);
  return (
    <>
      <PageHeader
        title={msg("filing.obligations")}
        description={msg("filing.obligations.intro")}
        actions={
          canManage && (
            <>
              <Button variant="secondary" onClick={() => setEditing("kenya")}>
                {msg("filing.kenya")}
              </Button>
              <Button onClick={() => setEditing("new")}>
                <Plus aria-hidden />
                {msg("filing.obligation.new")}
              </Button>
            </>
          )
        }
      />
      <QueryState query={obligations}>
        {(all) => (
          <DataTable
            label={msg("filing.obligations")}
            columns={columns}
            rows={all}
            rowId={(o) => o.code}
            onRowClick={canManage ? setEditing : undefined}
            searchable={all.length > 10}
            empty={<EmptyState title={msg("filing.obligations.empty")} />}
          />
        )}
      </QueryState>
      {editing === "kenya" && <KenyaDialog onClose={() => setEditing(null)} />}
      {editing !== null && editing !== "kenya" && (
        <ObligationDialog
          obligation={editing === "new" ? undefined : editing}
          onClose={() => setEditing(null)}
        />
      )}
    </>
  );
}

/** Adds the usual Kenyan taxes in one go. */
export function KenyaDialog({ onClose }: { onClose: () => void }) {
  const [startsOn, setStartsOn] = useState(lastMonth);
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("filing.kenya.title")}
      description={msg("filing.kenya.body")}
      submitLabel={msg("filing.kenya")}
      disabled={!startsOn}
      action={() => taxApi.addKenyan(startsOn)}
      refresh={refresh}
      onDone={() => toast.success(msg("filing.kenya.done"))}
    >
      <Field label={msg("filing.startsOn")} required hint={msg("filing.startsOnHint")}>
        <MonthInput value={startsOn} onChange={setStartsOn} />
      </Field>
    </ActionDialog>
  );
}

const kinds: ObligationKind[] = ["Manual", "Vat", "WithholdingTax", "WithholdingVat"];

function ObligationDialog({ obligation, onClose }: { obligation?: Obligation; onClose: () => void }) {
  const [code, setCode] = useState("");
  const [name, setName] = useState(obligation?.name ?? "");
  const [kind, setKind] = useState<ObligationKind>(obligation?.kind ?? "Manual");
  const [dueDay, setDueDay] = useState(String(obligation?.dueDay ?? 20));
  const [startsOn, setStartsOn] = useState(obligation ? (obligation.startsOn ?? "") : lastMonth);
  const [active, setActive] = useState(obligation?.isActive ?? true);
  const save = () => {
    const details = { name: name.trim(), dueDay: Number(dueDay), startsOn: startsOn || null };
    return obligation
      ? taxApi.updateObligation(obligation.code, { ...details, isActive: active })
      : taxApi.addObligation({ ...details, code: code.trim(), kind });
  };
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={obligation ? msg("party.edit", { name: obligation.name }) : msg("filing.obligation.new")}
      submitLabel={msg("filing.obligation.save")}
      action={save}
      refresh={refresh}
      onDone={(o) => toast.success(msg("party.saved", { name: o.name }))}
    >
      <Field label={msg("ledger.col.name")} required>
        <Input value={name} maxLength={100} onChange={(e) => setName(e.target.value)} />
      </Field>
      {!obligation && (
        <>
          <Field label={msg("ledger.col.code")} required hint={msg("item.codeHint")}>
            <Input value={code} maxLength={20} onChange={(e) => setCode(e.target.value.toUpperCase())} />
          </Field>
          <Field label={msg("filing.workedOut")} required>
            <Select value={kind} onChange={(e) => setKind(e.target.value as ObligationKind)}>
              {kinds.map((k) => (
                <option key={k} value={k}>
                  {msg(`filing.kind.${k}`)}
                </option>
              ))}
            </Select>
          </Field>
        </>
      )}
      <Field label={msg("filing.dueDay")} required hint={msg("filing.dueDayHint")} className="max-w-40">
        <AmountInput value={dueDay} onChange={(e) => setDueDay(e.target.value)} />
      </Field>
      <Field label={msg("filing.startsOn")} hint={msg("filing.startsOnHint")}>
        <MonthInput value={startsOn} onChange={setStartsOn} />
      </Field>
      {obligation && (
        <Checkbox
          label={msg("filing.obligation.active")}
          checked={active}
          onCheckedChange={(on) => setActive(on === true)}
        />
      )}
    </ActionDialog>
  );
}
