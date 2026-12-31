"use client";

import { useQuery } from "@tanstack/react-query";
import { PostingBadge } from "@/components/posting";
import { Badge, type Column, StatusBadge, TextLink, type Tone } from "@/components/ui";
import { ScreenLink } from "@/components/workspace/workspace";
import {
  type GoodsReceipt,
  type PurchaseOrder,
  type PurchaseReturn,
  purchasingApi,
  type ShipmentSummary,
  type SupplierInvoice,
} from "@/lib/api/procurement/purchasing";
import { formatDate, formatMoney, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";

export const paths = {
  orders: "/proc/purchase-orders",
  receipts: "/proc/goods-receipts",
  invoices: "/proc/supplier-invoices",
  returns: "/proc/returns",
  landedCosts: "/proc/landed-costs",
  shipments: "/proc/shipments",
};

/** Open orders only, or old ones would be missing: the backend sends the newest 500. */
export const useOrders = (openOnly = false) =>
  useQuery({
    queryKey: ["proc", "orders", { openOnly }],
    queryFn: () => purchasingApi.orders(openOnly ? "Open" : undefined),
  });

export const useShipments = () =>
  useQuery({ queryKey: ["proc", "shipments"], queryFn: purchasingApi.shipments });

const shipmentTones = {
  Preparing: "neutral",
  OnTheWay: "primary",
  Arrived: "warning",
  Cleared: "success",
  Closed: "neutral",
} satisfies Record<ShipmentSummary["state"], Tone>;

export function ShipmentBadge({ shipment }: { shipment: Pick<ShipmentSummary, "state" | "late"> }) {
  return (
    <Badge tone={shipment.late ? "danger" : shipmentTones[shipment.state]}>
      {msg(`ship.state.${shipment.state}`)}
      {shipment.late && `, ${msg("ship.late")}`}
    </Badge>
  );
}

type Line = PurchaseOrder["lines"][number];
const isApproved = (o: PurchaseOrder) => o.status === "Approved" && o.state !== "Cancelled";
export const isOpen = (o: PurchaseOrder) => o.status === "Approved" && o.state === "Open";
export const toReceive = (l: Line) => l.quantity - l.received;
export const toInvoice = (l: Line) => l.received - l.returned - l.invoiced;
export const canReceive = (o: PurchaseOrder) => isOpen(o) && o.lines.some((l) => toReceive(l) > 0);
/** Also on an order closed early: what came in is still paid for. */
export const canInvoice = (o: PurchaseOrder) => isApproved(o) && o.lines.some((l) => toInvoice(l) > 0);
export const isLate = (o: PurchaseOrder, now = today()) =>
  canReceive(o) && o.expectedDate !== null && o.expectedDate < now;

const tones = {
  ordered: "primary",
  partReceived: "warning",
  received: "success",
  late: "danger",
  closed: "neutral",
  cancelled: "neutral",
} satisfies Record<string, Tone>;

/** How far an approved order is. */
export function orderProgress(o: PurchaseOrder, now = today()): keyof typeof tones {
  if (o.state === "Cancelled") return "cancelled";
  if (o.state === "Closed") return "closed";
  if (isLate(o, now)) return "late";
  if (!canReceive(o)) return "received";
  return o.lines.some((l) => l.received > 0) ? "partReceived" : "ordered";
}

/** Approval first; after that, how far it is. */
export function OrderBadge({ order }: { order: PurchaseOrder }) {
  if (order.status !== "Approved") return <StatusBadge status={order.status} />;
  const progress = orderProgress(order);
  return <Badge tone={tones[progress]}>{msg(`po.progress.${progress}`)}</Badge>;
}

export function OrderLink({ id, number }: { id: string; number: string }) {
  return (
    <TextLink asChild>
      <ScreenLink href={`${paths.orders}/${id}`}>{number}</ScreenLink>
    </TextLink>
  );
}

/** On an order's page the column with the order itself is left out. */
export function receiptColumns(ofOneOrder = false): Column<GoodsReceipt>[] {
  return [
    { accessorKey: "number", header: msg("ledger.col.number"), meta: { primary: true } },
    ...(ofOneOrder ? [] : [{ accessorKey: "orderNumber", header: msg("po.one") }]),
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
      cell: ({ row }) => <PostingBadge record={row.original} done={msg("grn.received")} />,
    },
  ];
}

/** On an order's page the column with the order itself is left out. */
export function returnColumns(ofOneOrder = false): Column<PurchaseReturn>[] {
  return [
    { accessorKey: "number", header: msg("ledger.col.number"), meta: { primary: true } },
    ...(ofOneOrder ? [] : [{ accessorKey: "orderNumber", header: msg("po.one") }]),
    { accessorKey: "receiptNumber", header: msg("grn.one") },
    {
      accessorKey: "date",
      header: msg("ledger.journal.date"),
      cell: ({ row }) => formatDate(row.original.date),
    },
    { accessorKey: "reason", header: msg("note.why") },
    { accessorKey: "debitNoteNumber", header: msg("ap.note") },
    {
      accessorKey: "status",
      header: msg("ledger.col.status"),
      cell: ({ row }) => <PostingBadge record={row.original} done={msg("prt.done")} />,
    },
  ];
}

/** names: suppliers by code; left out on an order's page. */
export function invoiceColumns(names?: ReadonlyMap<string, string>): Column<SupplierInvoice>[] {
  return [
    { accessorKey: "number", header: msg("ledger.col.number"), meta: { primary: true } },
    ...(names
      ? ([
          {
            id: "supplier",
            accessorFn: (i) => names.get(i.supplierCode) ?? i.supplierCode,
            header: msg("ap.party"),
          },
          { accessorKey: "orderNumber", header: msg("po.one") },
        ] satisfies Column<SupplierInvoice>[])
      : []),
    { accessorKey: "supplierInvoiceNumber", header: msg("doc.partyNumberShort") },
    {
      accessorKey: "invoiceDate",
      header: msg("ledger.journal.date"),
      cell: ({ row }) => formatDate(row.original.invoiceDate),
    },
    { accessorKey: "billNumber", header: msg("ap.document") },
    {
      accessorKey: "grossTotal",
      header: msg("ledger.col.total"),
      meta: { numeric: true },
      cell: ({ row }) => formatMoney(row.original.grossTotal),
    },
  ];
}
