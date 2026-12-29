"use client";

import type { Side } from "@/components/ledger/trade";
import { Badge, type Column, StatusBadge, type Tone } from "@/components/ui";
import type { Refund, Settlement, TradeDocument, TradeNote } from "@/lib/api/ledger/trade";
import { formatDate, formatMoney, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";

export type PayState = "none" | "paid" | "partPaid" | "overdue" | "unpaid";
type Payable = Pick<TradeDocument, "journalId" | "outstanding" | "amountPaid" | "dueDate">;

/** How far an invoice or bill is paid; "none" while it is not posted (nobody owes it yet). */
export function payState(i: Payable, now = today()): PayState {
  if (!i.journalId) return "none";
  if (i.outstanding <= 0) return "paid";
  if (i.dueDate < now) return "overdue";
  return i.amountPaid > 0 ? "partPaid" : "unpaid";
}

const tones: Record<Exclude<PayState, "none">, Tone> = {
  paid: "success",
  partPaid: "primary",
  overdue: "danger",
  unpaid: "neutral",
};

/** Approval first; once posted, what matters is whether it is paid. */
export function DocumentBadge({ document }: { document: TradeDocument }) {
  const state = payState(document);
  if (state === "none") return <StatusBadge status={document.status} />;
  return <Badge tone={tones[state]}>{msg(`pay.${state}`)}</Badge>;
}

type Names = ReadonlyMap<string, string>;

/** names: customer or supplier names by code; leave out where every row is of the same one. */
export function documentColumns(side: Side, names?: Names): Column<TradeDocument>[] {
  return [
    {
      accessorKey: "number",
      header: msg("ledger.col.number"),
      meta: { primary: true },
      cell: ({ row }) => <span className="whitespace-nowrap">{row.original.number}</span>,
    },
    ...(names ? [partyColumn<TradeDocument>(side, names)] : []),
    ...(side.hasPartyNumber ? [{ accessorKey: "partyNumber", header: msg("doc.partyNumberShort") }] : []),
    { accessorKey: "description", header: msg("ledger.journal.description") },
    {
      accessorKey: "date",
      header: msg("ledger.journal.date"),
      cell: ({ row }) => formatDate(row.original.date),
    },
    { accessorKey: "dueDate", header: msg("doc.due"), cell: ({ row }) => formatDate(row.original.dueDate) },
    { accessorKey: "currencyCode", header: msg("doc.currency") },
    {
      accessorKey: "grossTotal",
      header: msg("ledger.col.total"),
      meta: { numeric: true },
      cell: ({ row }) => formatMoney(row.original.grossTotal),
    },
    {
      id: "outstanding",
      accessorFn: (i) => (i.journalId ? i.outstanding : null), // nobody owes it before it posts
      header: msg("doc.outstanding"),
      meta: { numeric: true },
      cell: ({ row }) => (row.original.journalId ? formatMoney(row.original.outstanding) : null),
    },
    {
      accessorKey: "status",
      header: msg("ledger.col.status"),
      cell: ({ row }) => <DocumentBadge document={row.original} />,
    },
  ];
}

export function settlementColumns(side: Side, names?: Names): Column<Settlement>[] {
  return [
    { accessorKey: "number", header: msg("ledger.col.number"), meta: { primary: true } },
    ...(names ? [partyColumn<Settlement>(side, names)] : []),
    {
      accessorKey: "date",
      header: msg("ledger.journal.date"),
      cell: ({ row }) => formatDate(row.original.date),
    },
    { accessorKey: "reference", header: msg("ledger.journal.reference") },
    { accessorKey: "currencyCode", header: msg("doc.currency") },
    {
      accessorKey: "amount",
      header: msg("doc.amount"),
      meta: { numeric: true },
      cell: ({ row }) => formatMoney(row.original.amount),
    },
    {
      accessorKey: "unallocated",
      header: msg("doc.unallocated"),
      meta: { numeric: true },
      cell: ({ row }) => formatMoney(row.original.unallocated),
    },
    {
      accessorKey: "status",
      header: msg("ledger.col.status"),
      cell: ({ row }) => <StatusBadge status={row.original.status} />,
    },
  ];
}

export function noteColumns(side: Side, names?: Names): Column<TradeNote>[] {
  return [
    { accessorKey: "number", header: msg("ledger.col.number"), meta: { primary: true } },
    ...(names ? [partyColumn<TradeNote>(side, names)] : []),
    { accessorKey: "documentNumber", header: msg(`${side.key}.document`) },
    { accessorKey: "description", header: msg("note.why") },
    {
      accessorKey: "date",
      header: msg("ledger.journal.date"),
      cell: ({ row }) => formatDate(row.original.date),
    },
    { accessorKey: "currencyCode", header: msg("doc.currency") },
    {
      accessorKey: "grossTotal",
      header: msg("ledger.col.total"),
      meta: { numeric: true },
      cell: ({ row }) => formatMoney(row.original.grossTotal),
    },
    {
      accessorKey: "available",
      header: msg("credit.left"),
      meta: { numeric: true },
      cell: ({ row }) => formatMoney(row.original.available),
    },
    {
      accessorKey: "status",
      header: msg("ledger.col.status"),
      cell: ({ row }) => <StatusBadge status={row.original.status} />,
    },
  ];
}

export function refundColumns(side: Side, names?: Names): Column<Refund>[] {
  return [
    { accessorKey: "number", header: msg("ledger.col.number"), meta: { primary: true } },
    ...(names ? [partyColumn<Refund>(side, names)] : []),
    { accessorKey: "sourceNumber", header: msg("credit.from") },
    {
      accessorKey: "date",
      header: msg("ledger.journal.date"),
      cell: ({ row }) => formatDate(row.original.date),
    },
    { accessorKey: "reference", header: msg("ledger.journal.reference") },
    { accessorKey: "currencyCode", header: msg("doc.currency") },
    {
      accessorKey: "amount",
      header: msg("doc.amount"),
      meta: { numeric: true },
      cell: ({ row }) => formatMoney(row.original.amount),
    },
    {
      accessorKey: "status",
      header: msg("ledger.col.status"),
      cell: ({ row }) => <StatusBadge status={row.original.status} />,
    },
  ];
}

function partyColumn<T extends { partyCode: string }>(side: Side, names: Names): Column<T> {
  return {
    id: "party",
    accessorFn: (row) => names.get(row.partyCode) ?? row.partyCode,
    header: msg(`${side.key}.party`),
  };
}
