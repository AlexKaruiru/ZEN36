"use client";

import { useState } from "react";
import { useBalances, useWarehouseNames, useWarehouses } from "@/components/inventory/pickers";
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
  Switch,
} from "@/components/ui";
import { useWorkspace } from "@/components/workspace/workspace";
import type { StockBalance } from "@/lib/api/inventory/stock";
import { formatDate, formatMoney, formatNumber } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { paths } from "./shared";

export default function BalancesScreen() {
  const { open } = useWorkspace();
  const [warehouseCode, setWarehouseCode] = useState("");
  const [includeZero, setIncludeZero] = useState(false);
  const balances = useBalances({ warehouseCode, includeZero });
  const { data: warehouses = [] } = useWarehouses();
  const names = useWarehouseNames();
  const columns: Column<StockBalance>[] = [
    { accessorKey: "itemName", header: msg("doc.line"), meta: { primary: true } },
    { accessorKey: "itemCode", header: msg("ledger.col.code") },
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
      accessorKey: "reserved",
      header: msg("stock.reserved"),
      meta: { numeric: true },
      cell: ({ row }) => row.original.reserved > 0 && formatNumber(row.original.reserved),
    },
    {
      accessorKey: "averageCost",
      header: msg("stock.averageCost"),
      meta: { numeric: true },
      cell: ({ row }) => formatMoney(row.original.averageCost),
    },
    {
      accessorKey: "value",
      header: msg("stock.value"),
      meta: { numeric: true },
      cell: ({ row }) => formatMoney(row.original.value),
    },
    {
      accessorKey: "lastMoveDate",
      header: msg("stock.lastMove"),
      cell: ({ row }) => row.original.lastMoveDate && formatDate(row.original.lastMoveDate),
    },
  ];
  return (
    <>
      <PageHeader title={msg("menu.inv.balances")} description={msg("stock.balances.intro")} />
      <QueryState query={balances}>
        {(rows) => (
          <div className="space-y-6">
            <Card>
              <CardBody>
                <Facts
                  items={[
                    {
                      label: msg("stock.totalValue"),
                      value: formatMoney(rows.reduce((sum, b) => sum + b.value, 0)),
                    },
                    {
                      label: msg("menu.inv.items"),
                      value: formatNumber(new Set(rows.map((b) => b.itemCode)).size),
                    },
                  ]}
                />
              </CardBody>
            </Card>
            <DataTable
              label={msg("menu.inv.balances")}
              columns={columns}
              rows={rows}
              rowId={(b) => `${b.itemCode} ${b.warehouseCode}`}
              onRowClick={(b) => open(`${paths.items}/${encodeURIComponent(b.itemCode)}`)}
              toolbar={
                <>
                  <Switch
                    label={msg("stock.includeZero")}
                    checked={includeZero}
                    onCheckedChange={setIncludeZero}
                  />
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
              empty={<EmptyState title={msg("stock.balances.empty")} />}
            />
          </div>
        )}
      </QueryState>
    </>
  );
}
