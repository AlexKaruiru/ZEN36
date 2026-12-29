"use client";

import { useQuery } from "@tanstack/react-query";
import { PostingBadge } from "@/components/posting";
import { Badge, type Column, StatusBadge, TextLink, type Tone } from "@/components/ui";
import { ScreenLink } from "@/components/workspace/workspace";
import {
  type Delivery,
  type SalesInvoice,
  type SalesOrder,
  type SalesReturn,
  sellingApi,
} from "@/lib/api/sales/selling";
import { formatDate, formatMoney, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";

export const paths = {
  orders: "/sales/sales-orders",
  deliveries: "/sales/deliveries",
  invoices: "/sales/sales-invoices",
  returns: "/sales/returns",
};

/** Open orders only, or old ones would be missing: the backend sends the newest 500. */
export const useOrders = (openOnly = false) =>
  useQuery({
    queryKey: ["sales", "orders", { openOnly }],
    queryFn: () => sellingApi.orders(openOnly ? "Open" : undefined),
  });

type Line = SalesOrder["lines"][number];
const isApproved = (o: SalesOrder) => o.status === "Approved" && o.state !== "Cancelled";
export const isOpen = (o: SalesOrder) => o.status === "Approved" && o.state === "Open";
export const toDeliver = (l: Line) => l.quantity - l.delivered;
export const toInvoice = (l: Line) => l.delivered - l.returned - l.invoiced;
export const canDeliver = (o: SalesOrder) => isOpen(o) && o.lines.some((l) => toDeliver(l) > 0);
/** Also on an order closed early: what went out is still invoiced. */
export const canInvoice = (o: SalesOrder) => isApproved(o) && o.lines.some((l) => toInvoice(l) > 0);
export const isLate = (o: SalesOrder, now = today()) =>
  canDeliver(o) && o.expectedDate !== null && o.expectedDate < now;

const tones = {
  ordered: "primary",
  partDelivered: "warning",
  delivered: "success",
  late: "danger",
  closed: "neutral",
  cancelled: "neutral",
} satisfies Record<string, Tone>;

/** How far an approved order is. */
export function orderProgress(o: SalesOrder, now = today()): keyof typeof tones {
  if (o.state === "Cancelled") return "cancelled";
  if (o.state === "Closed") return "closed";
  if (isLate(o, now)) return "late";
  if (!canDeliver(o)) return "delivered";
  return o.lines.some((l) => l.delivered > 0) ? "partDelivered" : "ordered";
}

/** Approval first; after that, how far it is. */
export function OrderBadge({ order }: { order: SalesOrder }) {
  if (order.status !== "Approved") return <StatusBadge status={order.status} />;
  const progress = orderProgress(order);
  return <Badge tone={tones[progress]}>{msg(`so.progress.${progress}`)}</Badge>;
}

export function OrderLink({ id, number }: { id: string; number: string }) {
  return (
    <TextLink asChild>
      <ScreenLink href={`${paths.orders}/${id}`}>{number}</ScreenLink>
    </TextLink>
  );
}

/** On an order's page the column with the order itself is left out. */
export function deliveryColumns(ofOneOrder = false): Column<Delivery>[] {
  return [
    { accessorKey: "number", header: msg("ledger.col.number"), meta: { primary: true } },
    ...(ofOneOrder ? [] : [{ accessorKey: "orderNumber", header: msg("so.one") }]),
    {
      accessorKey: "date",
      header: msg("ledger.journal.date"),
      cell: ({ row }) => formatDate(row.original.date),
    },
    { accessorKey: "warehouseCode", header: msg("stock.warehouse") },
    { accessorKey: "notes", header: msg("doc.notes") },
    {
      accessorKey: "status",
      header: msg("ledger.col.status"),
      cell: ({ row }) => <PostingBadge record={row.original} done={msg("dn.delivered")} />,
    },
  ];
}

/** On an order's page the column with the order itself is left out. */
export function returnColumns(ofOneOrder = false): Column<SalesReturn>[] {
  return [
    { accessorKey: "number", header: msg("ledger.col.number"), meta: { primary: true } },
    ...(ofOneOrder ? [] : [{ accessorKey: "orderNumber", header: msg("so.one") }]),
    { accessorKey: "deliveryNumber", header: msg("dn.one") },
    {
      accessorKey: "date",
      header: msg("ledger.journal.date"),
      cell: ({ row }) => formatDate(row.original.date),
    },
    { accessorKey: "reason", header: msg("note.why") },
    { accessorKey: "creditNoteNumber", header: msg("ar.note") },
    {
      accessorKey: "status",
      header: msg("ledger.col.status"),
      cell: ({ row }) => <PostingBadge record={row.original} done={msg("srt.done")} />,
    },
  ];
}

/** names: customers by code; left out on an order's page. */
export function invoiceColumns(names?: ReadonlyMap<string, string>): Column<SalesInvoice>[] {
  return [
    { accessorKey: "number", header: msg("ledger.col.number"), meta: { primary: true } },
    ...(names
      ? ([
          {
            id: "customer",
            accessorFn: (i) => names.get(i.customerCode) ?? i.customerCode,
            header: msg("ar.party"),
          },
          { accessorKey: "orderNumber", header: msg("so.one") },
        ] satisfies Column<SalesInvoice>[])
      : []),
    {
      accessorKey: "invoiceDate",
      header: msg("ledger.journal.date"),
      cell: ({ row }) => formatDate(row.original.invoiceDate),
    },
    { accessorKey: "arInvoiceNumber", header: msg("si.arInvoice") },
    {
      accessorKey: "grossTotal",
      header: msg("ledger.col.total"),
      meta: { numeric: true },
      cell: ({ row }) => formatMoney(row.original.grossTotal),
    },
  ];
}
