"use client";

import { useState } from "react";
import { ExpiryBadge } from "@/components/inventory/expiry-badge";
import { useBatches, useWarehouseNames, useWarehouses } from "@/components/inventory/pickers";
import { QueryState } from "@/components/query-state";
import {
  Card,
  CardBody,
  type Column,
  DataTable,
  EmptyState,
  Facts,
  PageHeader,
  Select,
} from "@/components/ui";
import { useWorkspace } from "@/components/workspace/workspace";
import type { BatchOnHand } from "@/lib/api/inventory/stock";
import { formatDate, formatMoney, formatNumber } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { batchPath } from "./shared";

const within = ["30", "60", "90"];

/** What expires first at the top: sell it now, or take it off the shelf. */
export default function BatchesScreen() {
  const { open } = useWorkspace();
  const [warehouseCode, setWarehouseCode] = useState("");
  const [expiry, setExpiry] = useState("");
  const days = expiry === "" ? undefined : expiry === "expired" ? 0 : Number(expiry);
  const batches = useBatches({ warehouseCode, expiringInDays: days });
  const { data: warehouses = [] } = useWarehouses();
  const names = useWarehouseNames();
  const columns: Column<BatchOnHand>[] = [
    { accessorKey: "itemName", header: msg("doc.line"), meta: { primary: true } },
    { accessorKey: "itemCode", header: msg("ledger.col.code") },
    { accessorKey: "batch", header: msg("batch.number") },
    {
      accessorKey: "expiryDate",
      header: msg("batch.expires"),
      cell: ({ row: { original: b } }) => (b.expiryDate ? formatDate(b.expiryDate) : msg("batch.noExpiry")),
    },
    {
      accessorKey: "daysLeft",
      header: msg("batch.left"),
      cell: ({ row }) => <ExpiryBadge daysLeft={row.original.daysLeft} />,
    },
    {
      id: "warehouse",
      accessorFn: (b) => names.get(b.warehouseCode) ?? b.warehouseCode,
      header: msg("stock.warehouse"),
    },
    {
      accessorKey: "quantity",
      header: msg("stock.onHand"),
      meta: { numeric: true },
      cell: ({ row: { original: b } }) => `${formatNumber(b.quantity)} ${b.unit}`,
    },
    {
      accessorKey: "value",
      header: msg("stock.value"),
      meta: { numeric: true },
      cell: ({ row }) => formatMoney(row.original.value),
    },
  ];
  return (
    <>
      <PageHeader title={msg("menu.inv.batches")} description={msg("batch.intro")} />
      <QueryState query={batches}>
        {(all) => {
          const isExpired = (b: BatchOnHand) => b.daysLeft !== null && b.daysLeft < 0;
          const rows = expiry === "expired" ? all.filter(isExpired) : all;
          const value = (of: BatchOnHand[]) => formatMoney(of.reduce((sum, b) => sum + b.value, 0));
          return (
            <div className="space-y-6">
              <Card>
                <CardBody>
                  <Facts
                    items={[
                      { label: msg("stock.totalValue"), value: value(rows) },
                      { label: msg("batch.expiredValue"), value: value(rows.filter(isExpired)) },
                    ]}
                  />
                </CardBody>
              </Card>
              <DataTable
                label={msg("menu.inv.batches")}
                columns={columns}
                rows={rows}
                rowId={(b) => `${b.itemCode} ${b.batch} ${b.warehouseCode}`}
                onRowClick={(b) => open(batchPath(b))}
                toolbar={
                  <>
                    <Select
                      aria-label={msg("batch.expires")}
                      value={expiry}
                      onChange={(e) => setExpiry(e.target.value)}
                    >
                      <option value="">{msg("batch.all")}</option>
                      <option value="expired">{msg("batch.expired")}</option>
                      {within.map((d) => (
                        <option key={d} value={d}>
                          {msg("batch.within", { days: d })}
                        </option>
                      ))}
                    </Select>
                    <Select
                      aria-label={msg("stock.warehouse")}
                      value={warehouseCode}
                      onChange={(e) => setWarehouseCode(e.target.value)}
                    >
                      <option value="">{msg("stock.allWarehouses")}</option>
                      {warehouses.map((w) => (
                        <option key={w.code} value={w.code}>
                          {w.name}
                        </option>
                      ))}
                    </Select>
                  </>
                }
                empty={<EmptyState title={msg(expiry ? "batch.noneExpiring" : "batch.empty")} />}
              />
            </div>
          );
        }}
      </QueryState>
    </>
  );
}
