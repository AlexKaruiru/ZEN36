"use client";

import { useQuery } from "@tanstack/react-query";
import { useEffect, useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { PostingBadge } from "@/components/posting";
import { QueryState } from "@/components/query-state";
import {
  Alert,
  Button,
  Card,
  CardBody,
  type Column,
  DataTable,
  Facts,
  PageHeader,
  Section,
  toast,
} from "@/components/ui";
import { useCan, useScreenTab, useWorkspace } from "@/components/workspace/workspace";
import { purchasingApi, type Shipment } from "@/lib/api/procurement/purchasing";
import { formatDate, formatDateTime, formatMoney, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { LandedItems } from "./landed-items";
import { OrderLink, paths, ShipmentBadge } from "./shared";

const papers: Column<Shipment["papers"][number]>[] = [
  { accessorKey: "kind", header: msg("ship.paper"), meta: { primary: true } },
  { accessorKey: "number", header: msg("ledger.col.number") },
  {
    accessorKey: "receivedOn",
    header: msg("ship.receivedOn"),
    cell: ({ row }) =>
      row.original.receivedOn ? formatDate(row.original.receivedOn) : msg("ship.stillToCome"),
  },
];
const costs: Column<Shipment["costs"][number]>[] = [
  { accessorKey: "description", header: msg("landed.cost"), meta: { primary: true } },
  { id: "basis", accessorFn: (c) => msg(`landed.basis.${c.basis}`), header: msg("landed.sharedBy") },
  {
    accessorKey: "amount",
    header: msg("doc.amount"),
    meta: { numeric: true },
    cell: ({ row }) => formatMoney(row.original.amount),
  },
];
/** The badge looks at when it was booked; here only whether it was. */
const badge = (number: string, r: { status: Shipment["receipts"][number]["status"]; posted: boolean }) => ({
  number,
  status: r.status,
  postedAt: r.posted ? "posted" : null,
  postingError: null,
});
const receipts: Column<Shipment["receipts"][number]>[] = [
  { accessorKey: "receiptNumber", header: msg("ledger.col.number"), meta: { primary: true } },
  { accessorKey: "orderNumber", header: msg("po.one") },
  { accessorKey: "date", header: msg("grn.date"), cell: ({ row }) => formatDate(row.original.date) },
  {
    accessorKey: "status",
    header: msg("ledger.col.status"),
    cell: ({ row }) => (
      <PostingBadge record={badge(row.original.receiptNumber, row.original)} done={msg("grn.received")} />
    ),
  },
];
const landed: Column<Shipment["landedCosts"][number]>[] = [
  { accessorKey: "number", header: msg("ledger.col.number"), meta: { primary: true } },
  {
    accessorKey: "date",
    header: msg("ledger.journal.date"),
    cell: ({ row }) => formatDate(row.original.date),
  },
  {
    accessorKey: "total",
    header: msg("ledger.col.total"),
    meta: { numeric: true },
    cell: ({ row }) => formatMoney(row.original.total),
  },
  {
    accessorKey: "status",
    header: msg("ledger.col.status"),
    cell: ({ row }) => (
      <PostingBadge record={badge(row.original.number, row.original)} done={msg("landed.done")} />
    ),
  },
];

export default function ShipmentScreen() {
  const id = useScreenTab().params.id ?? "";
  const found = useQuery({ queryKey: ["proc", "shipment", id], queryFn: () => purchasingApi.shipment(id) });
  return <QueryState query={found}>{(s) => <ShipmentPage shipment={s} />}</QueryState>;
}

function ShipmentPage({ shipment: s }: { shipment: Shipment }) {
  const { setTitle } = useScreenTab();
  useEffect(() => setTitle(s.number), [setTitle, s.number]);
  const { open } = useWorkspace();
  const [closing, setClosing] = useState(false);
  const mayEdit = useCan("proc.orders.edit");
  const mayReceive = useCan("proc.receipts.edit");
  const closed = s.state === "Closed";
  const storage = s.freeUntil !== null && s.freeUntil < today();
  const date = (label: string, value: string | null) => ({ label, value: value && formatDate(value) });
  return (
    <>
      <PageHeader
        title={
          <span className="flex items-center gap-3">
            {s.number}
            <ShipmentBadge shipment={s} />
          </span>
        }
        description={s.notes}
        actions={
          <>
            {mayEdit && (
              <Button variant="secondary" onClick={() => setClosing(true)}>
                {msg(closed ? "ship.reopen" : "ship.close")}
              </Button>
            )}
            {mayEdit && !closed && (
              <Button variant="secondary" onClick={() => open(`${paths.shipments}/${s.id}/edit`)}>
                {msg("common.edit")}
              </Button>
            )}
            {mayReceive && !closed && s.receipts.some((r) => r.posted) && (
              <Button onClick={() => open(`${paths.shipments}/${s.id}/costs`)}>
                {msg("landed.fromReceipt")}
              </Button>
            )}
          </>
        }
      />
      <ActionDialog
        open={closing}
        onClose={() => setClosing(false)}
        title={`${msg(closed ? "ship.reopen" : "ship.close")}: ${s.number}`}
        description={msg(closed ? "ship.reopenBody" : "ship.closeBody")}
        submitLabel={msg(closed ? "ship.reopen" : "ship.close")}
        action={() => purchasingApi.endShipment(s.id, closed ? "reopen" : "close")}
        refresh={[["proc"]]}
        onDone={() => toast.success(msg(closed ? "ship.reopened" : "ship.closedDone", { number: s.number }))}
      />
      <div className="space-y-6">
        {s.late && <Alert tone="warning">{msg(storage ? "ship.storageRuns" : "ship.shouldBeHere")}</Alert>}
        <Card>
          <CardBody>
            <Facts
              items={[
                {
                  label: msg("menu.proc.purchase_orders"),
                  value: (
                    <span className="flex flex-col">
                      {s.orders.map((o) => (
                        <span key={o.orderId}>
                          <OrderLink id={o.orderId} number={o.orderNumber} /> {o.supplierName}
                        </span>
                      ))}
                    </span>
                  ),
                },
                { label: msg("ship.mode"), value: msg(`ship.mode.${s.mode}`) },
                { label: msg("ship.carrier"), value: s.carrier },
                { label: msg("ship.transportNumber"), value: s.transportNumber },
                { label: msg("ship.containers"), value: s.containers },
                { label: msg("ship.port"), value: s.port },
                { label: msg("ship.agent"), value: s.agent },
                { label: msg("ship.declarationNumber"), value: s.declarationNumber },
                { label: msg("ship.entryNumber"), value: s.entryNumber },
                date(msg("ship.departedOn"), s.departedOn),
                date(msg("ship.expectedOn"), s.expectedOn),
                date(msg("ship.arrivedOn"), s.arrivedOn),
                date(msg("ship.freeUntil"), s.freeUntil),
                date(msg("ship.clearedOn"), s.clearedOn),
                {
                  label: msg("ship.expectedCosts"),
                  value: s.costs.length > 0 && formatMoney(s.expectedCosts),
                },
                {
                  label: msg("ship.actualCosts"),
                  value: s.landedCosts.length > 0 && formatMoney(s.actualCosts),
                },
                { label: msg("ship.changedBy"), value: `${s.changedBy}, ${formatDateTime(s.changedAt)}` },
              ]}
            />
          </CardBody>
        </Card>
        {s.papers.length > 0 && (
          <Section title={msg("ship.papers")}>
            <DataTable
              label={msg("ship.papers")}
              columns={papers}
              rows={s.papers}
              rowId={(p) => String(s.papers.indexOf(p))}
              searchable={false}
              pageSize={100}
            />
          </Section>
        )}
        {s.costs.length > 0 && (
          <Section title={msg("ship.expectedCosts")}>
            <DataTable
              label={msg("ship.expectedCosts")}
              columns={costs}
              rows={s.costs}
              rowId={(c) => String(s.costs.indexOf(c))}
              searchable={false}
              pageSize={100}
            />
          </Section>
        )}
        {s.receipts.length > 0 && (
          <Section title={msg("menu.proc.goods_receipts")}>
            <DataTable
              label={msg("menu.proc.goods_receipts")}
              columns={receipts}
              rows={s.receipts}
              rowId={(r) => r.receiptId}
              onRowClick={(r) => open(`${paths.receipts}/${r.receiptId}`)}
              searchable={false}
            />
          </Section>
        )}
        {s.landedCosts.length > 0 && (
          <Section title={msg("menu.proc.landed_costs")}>
            <DataTable
              label={msg("menu.proc.landed_costs")}
              columns={landed}
              rows={s.landedCosts}
              rowId={(c) => c.landedCostId}
              onRowClick={(c) => open(`${paths.landedCosts}/${c.landedCostId}`)}
              searchable={false}
            />
          </Section>
        )}
        {s.items.length > 0 && (
          <Section title={msg("landed.items")}>
            <LandedItems items={s.items} />
          </Section>
        )}
      </div>
    </>
  );
}
