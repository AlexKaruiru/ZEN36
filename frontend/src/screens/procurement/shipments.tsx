"use client";

import { useState } from "react";
import { QueryState } from "@/components/query-state";
import { Button, type Column, DataTable, EmptyState, PageHeader, Select } from "@/components/ui";
import { useCan, useWorkspace } from "@/components/workspace/workspace";
import type { ShipmentSummary } from "@/lib/api/procurement/purchasing";
import { formatDate } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { paths, ShipmentBadge, useShipments } from "./shared";

const views = {
  open: (s: ShipmentSummary) => s.state !== "Closed",
  late: (s: ShipmentSummary) => s.late,
  papers: (s: ShipmentSummary) => s.state !== "Closed" && s.papersMissing > 0,
  all: () => true,
};
type View = keyof typeof views;

const day = (key: "expectedOn" | "arrivedOn" | "freeUntil", header: string): Column<ShipmentSummary> => ({
  accessorKey: key,
  header,
  cell: ({ row }) => row.original[key] && formatDate(row.original[key]),
});
const columns: Column<ShipmentSummary>[] = [
  { accessorKey: "number", header: msg("ledger.col.number"), meta: { primary: true } },
  {
    id: "suppliers",
    accessorFn: (s) => [...new Set(s.orders.map((o) => o.supplierName))].join(", "),
    header: msg("ap.party"),
  },
  {
    id: "orders",
    accessorFn: (s) => s.orders.map((o) => o.orderNumber).join(", "),
    header: msg("menu.proc.purchase_orders"),
  },
  { accessorKey: "transportNumber", header: msg("ship.transportNumber") },
  { accessorKey: "port", header: msg("ship.port") },
  day("expectedOn", msg("ship.expectedOn")),
  day("arrivedOn", msg("ship.arrivedOn")),
  day("freeUntil", msg("ship.freeUntil")),
  { accessorKey: "papersMissing", header: msg("ship.papersMissing"), meta: { numeric: true } },
  {
    accessorKey: "state",
    header: msg("ledger.col.status"),
    cell: ({ row }) => <ShipmentBadge shipment={row.original} />,
  },
];

export default function ShipmentsScreen() {
  const { open } = useWorkspace();
  const canAdd = useCan("proc.orders.edit");
  const all = useShipments();
  const [view, setView] = useState<View>("open");
  return (
    <>
      <PageHeader
        title={msg("menu.proc.shipments")}
        description={msg("ship.intro")}
        actions={canAdd && <Button onClick={() => open(`${paths.shipments}/new`)}>{msg("ship.new")}</Button>}
      />
      <QueryState query={all}>
        {(rows) => (
          <DataTable
            label={msg("menu.proc.shipments")}
            columns={columns}
            rows={rows.filter(views[view])}
            rowId={(s) => s.id}
            onRowClick={(s) => open(`${paths.shipments}/${s.id}`)}
            toolbar={
              <Select
                aria-label={msg("common.show")}
                value={view}
                onChange={(e) => setView(e.target.value as View)}
              >
                {(Object.keys(views) as View[]).map((v) => (
                  <option key={v} value={v}>
                    {msg(`ship.view.${v}`)}
                  </option>
                ))}
              </Select>
            }
            empty={<EmptyState title={msg(rows.length === 0 ? "ship.empty" : "ship.noneInView")} />}
          />
        )}
      </QueryState>
    </>
  );
}
