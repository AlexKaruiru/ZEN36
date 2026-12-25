"use client";

import { useQuery } from "@tanstack/react-query";
import { useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { receivables } from "@/components/ledger/trade";
import { QueryState } from "@/components/query-state";
import {
  Badge,
  Button,
  type Column,
  DataTable,
  DateRange,
  EmptyState,
  Field,
  Input,
  MonthInput,
  PageHeader,
  Select,
  Tabs,
  toast,
} from "@/components/ui";
import { useCan, useWorkspace } from "@/components/workspace/workspace";
import {
  type BilledVisit,
  type Claim,
  hospitalApi,
  type Payer,
  type QueueEntry,
} from "@/lib/api/hospital/hospital";
import { endOfMonth, formatDate, formatDateTime, formatMoney, formatNumber, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { billPath, payerName, refresh, StageBadge, usePayers, useQueue } from "./shared";

export default function BillingScreen() {
  const canBill = useCan("hms.billing");
  const canClaim = useCan("hms.claims");
  return (
    <>
      <PageHeader title={msg("menu.hms.billing")} description={msg("hospital.billing.intro")} />
      <Tabs
        tabs={[
          ...(canBill
            ? [
                { id: "open", label: msg("hospital.toBill"), content: <ToBill /> },
                { id: "billed", label: msg("hospital.billed"), content: <Billed /> },
              ]
            : []),
          ...(canClaim ? [{ id: "claims", label: msg("hospital.claims"), content: <Claims /> }] : []),
        ]}
      />
    </>
  );
}

const visitColumns = (payers: Payer[] | undefined): Column<QueueEntry>[] => [
  { accessorKey: "patientName", header: msg("hospital.patient"), meta: { primary: true } },
  { accessorKey: "visitNo", header: msg("hospital.visitNo") },
  {
    accessorKey: "startedAt",
    header: msg("hospital.arrived"),
    cell: ({ row }) => formatDateTime(row.original.startedAt),
  },
  { id: "payer", accessorFn: (q) => payerName(payers, q.payerCode), header: msg("hospital.paidBy") },
  {
    id: "stage",
    accessorFn: (q) => msg(`hospital.stage.${q.stage}`),
    header: msg("ledger.col.status"),
    cell: ({ row }) => <StageBadge stage={row.original.stage} />,
  },
  {
    accessorKey: "pendingOrders",
    header: msg("hospital.pending"),
    meta: { numeric: true },
    cell: ({ row }) =>
      row.original.pendingOrders > 0 && (
        <Badge tone="warning">{formatNumber(row.original.pendingOrders)}</Badge>
      ),
  },
];

/** Every visit that is still open, those sent to billing first. Somebody in a bed is discharged first. */
function ToBill() {
  const { open } = useWorkspace();
  const { data: payers } = usePayers();
  const queue = useQueue();
  return (
    <QueryState query={queue}>
      {(all) => (
        <DataTable
          label={msg("hospital.toBill")}
          columns={visitColumns(payers)}
          rows={all
            .filter((q) => !q.inBed)
            .sort((a, b) => Number(b.stage === "Billing") - Number(a.stage === "Billing"))}
          rowId={(q) => q.visitNo}
          onRowClick={(q) => open(billPath(q.visitNo))}
          empty={<EmptyState title={msg("hospital.toBill.empty")} />}
        />
      )}
    </QueryState>
  );
}

const thisMonth = () => ({ from: `${today().slice(0, 8)}01`, to: endOfMonth(today()) });
const money = <T,>(key: keyof T & string, label: string): Column<T> => ({
  accessorKey: key,
  header: label,
  meta: { numeric: true },
  cell: ({ row }) => formatMoney(row.original[key] as number),
});

function Billed() {
  const { open } = useWorkspace();
  const { data: payers } = usePayers();
  const [range, setRange] = useState(thisMonth);
  const billed = useQuery({
    queryKey: ["hospital", "billed", range],
    queryFn: () => hospitalApi.billed(range),
  });
  const columns: Column<BilledVisit>[] = [
    { accessorKey: "patientName", header: msg("hospital.patient"), meta: { primary: true } },
    { accessorKey: "visitNo", header: msg("hospital.visitNo") },
    {
      accessorKey: "closedAt",
      header: msg("hospital.billedAt"),
      cell: ({ row }) => formatDateTime(row.original.closedAt),
    },
    { id: "payer", accessorFn: (b) => payerName(payers, b.payerCode), header: msg("hospital.paidBy") },
    money("total", msg("ledger.col.total")),
    money("payerAmount", msg("hospital.payerPays")),
    money("patientAmount", msg("hospital.patientPays")),
  ];
  return (
    <QueryState query={billed}>
      {(all) => (
        <DataTable
          label={msg("hospital.billed")}
          columns={columns}
          rows={all}
          rowId={(b) => b.visitNo}
          onRowClick={(b) => open(billPath(b.visitNo))}
          toolbar={<DateRange value={range} onChange={(r) => r.from && r.to && setRange(r)} />}
          empty={<EmptyState title={msg("hospital.billed.empty")} />}
        />
      )}
    </QueryState>
  );
}

function Claims() {
  const { open } = useWorkspace();
  const { data: payers } = usePayers();
  const seesInvoices = useCan("fin.ar.view");
  const [range, setRange] = useState(thisMonth);
  const [payer, setPayer] = useState("");
  const [sending, setSending] = useState(false);
  const claims = useQuery({
    queryKey: ["hospital", "claims", range],
    queryFn: () => hospitalApi.claims(range),
  });
  const columns: Column<Claim>[] = [
    { accessorKey: "invoiceNumber", header: msg("hospital.invoice"), meta: { primary: true } },
    { id: "payer", accessorFn: (c) => payerName(payers, c.payerCode), header: msg("hospital.payer") },
    { accessorKey: "patientName", header: msg("hospital.patient") },
    { accessorKey: "memberNo", header: msg("hospital.memberNo") },
    { accessorKey: "preAuthNo", header: msg("hospital.preAuth") },
    {
      accessorKey: "billedOn",
      header: msg("hospital.billedAt"),
      cell: ({ row }) => formatDate(row.original.billedOn),
    },
    money("amount", msg("doc.amount")),
    {
      id: "status",
      accessorFn: (c) => msg(`hospital.claim.${c.status}`),
      header: msg("ledger.col.status"),
      cell: ({ row: { original: c } }) => (
        <Badge tone={c.status === "Submitted" ? "success" : "warning"}>
          {msg(`hospital.claim.${c.status}`)}
        </Badge>
      ),
    },
    { accessorKey: "batch", header: msg("hospital.batch") },
  ];
  const others = payers?.filter((p) => p.kind !== "Cash") ?? [];
  return (
    <QueryState query={claims}>
      {(all) => (
        <>
          <DataTable
            label={msg("hospital.claims")}
            columns={columns}
            rows={payer ? all.filter((c) => c.payerCode === payer) : all}
            rowId={(c) => c.invoiceNumber}
            onRowClick={
              seesInvoices
                ? (c) =>
                    open(
                      `${receivables.paths.parties}/${others.find((p) => p.code === c.payerCode)?.customerCode ?? ""}`,
                    )
                : undefined
            }
            toolbar={
              <>
                <DateRange value={range} onChange={(r) => r.from && r.to && setRange(r)} />
                <PayerFilter payers={others} value={payer} onChange={setPayer} />
                <Button onClick={() => setSending(true)}>{msg("hospital.claims.send")}</Button>
              </>
            }
            empty={<EmptyState title={msg("hospital.claims.empty")} />}
          />
          {sending && <SendDialog payers={others} first={payer} onClose={() => setSending(false)} />}
        </>
      )}
    </QueryState>
  );
}

function PayerFilter({
  payers,
  value,
  onChange,
}: {
  payers: Payer[];
  value: string;
  onChange: (code: string) => void;
}) {
  return (
    <Select aria-label={msg("hospital.payer")} value={value} onChange={(e) => onChange(e.target.value)}>
      <option value="">{msg("hospital.allPayers")}</option>
      {payers.map((p) => (
        <option key={p.code} value={p.code}>
          {p.name}
        </option>
      ))}
    </Select>
  );
}

/** Notes which claims of a month went to the payer, under one reference. The list itself is sent as the file of "Preview". */
function SendDialog({ payers, first, onClose }: { payers: Payer[]; first: string; onClose: () => void }) {
  const [payerCode, setPayer] = useState(first);
  const [month, setMonth] = useState(`${today().slice(0, 8)}01`);
  const [batch, setBatch] = useState("");
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("hospital.claims.send")}
      description={msg("hospital.claims.sendBody")}
      submitLabel={msg("hospital.claims.sent")}
      action={() =>
        hospitalApi.submitClaims({
          payerCode,
          year: Number(month.slice(0, 4)),
          month: Number(month.slice(5, 7)),
          batch,
        })
      }
      refresh={refresh}
      onDone={(s) =>
        toast.success(msg("hospital.claims.done", { count: s.claims, amount: formatMoney(s.amount) }))
      }
    >
      <Field label={msg("hospital.payer")} required>
        <Select value={payerCode} onChange={(e) => setPayer(e.target.value)}>
          <option value="">{msg("hospital.pickPayer")}</option>
          {payers.map((p) => (
            <option key={p.code} value={p.code}>
              {p.name}
            </option>
          ))}
        </Select>
      </Field>
      <Field label={msg("month.pick")} required>
        <MonthInput value={month} onChange={setMonth} />
      </Field>
      <Field label={msg("hospital.batch")} required hint={msg("hospital.batch.hint")}>
        <Input value={batch} maxLength={50} onChange={(e) => setBatch(e.target.value)} />
      </Field>
    </ActionDialog>
  );
}
