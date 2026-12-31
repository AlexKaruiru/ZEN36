"use client";

import { useQuery } from "@tanstack/react-query";
import { Plus } from "lucide-react";
import { useState } from "react";
import { useWarehouseNames } from "@/components/inventory/pickers";
import { isRefused, PostingBadge } from "@/components/posting";
import { QueryState } from "@/components/query-state";
import {
  Button,
  type Column,
  DataTable,
  EmptyState,
  Menu,
  MenuItem,
  PageHeader,
  Select,
} from "@/components/ui";
import { useWorkspace } from "@/components/workspace/workspace";
import { type AnyStockKind, type StockDocument, stockApi } from "@/lib/api/inventory/stock";
import { formatDate, formatMoney } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { allKinds, documentValue, kinds, paths } from "./shared";

const views = {
  all: () => true,
  pending: (d: StockDocument) => d.status === "Pending",
  refused: isRefused,
};
type View = keyof typeof views;

export default function StockDocumentsScreen() {
  const { open, access } = useWorkspace();
  const [view, setView] = useState<View>("all");
  const [kind, setKind] = useState<AnyStockKind | "">("");
  const documents = useQuery({
    queryKey: ["inv", "documents", { kind }],
    queryFn: () => stockApi.documents(kind || undefined),
    placeholderData: (previous) => previous,
  });
  const names = useWarehouseNames();
  const mayAdd = allKinds.filter((k) => access?.permissions.has(kinds[k].permission));
  const columns: Column<StockDocument>[] = [
    { accessorKey: "number", header: msg("ledger.col.number"), meta: { primary: true } },
    { id: "kind", accessorFn: (d) => msg(`stock.kind.${d.kind}`), header: msg("stock.what") },
    {
      accessorKey: "date",
      header: msg("ledger.journal.date"),
      cell: ({ row }) => formatDate(row.original.date),
    },
    {
      id: "warehouse",
      accessorFn: (d) =>
        [d.warehouseCode, d.toWarehouseCode]
          .filter((c) => c !== null)
          .map((c) => names.get(c) ?? c)
          .join(" → "),
      header: msg("stock.warehouse"),
    },
    { accessorKey: "reference", header: msg("ledger.journal.reference") },
    {
      id: "value",
      accessorFn: documentValue,
      header: msg("stock.value"),
      meta: { numeric: true },
      cell: ({ getValue }) => getValue() !== null && formatMoney(getValue() as number),
    },
    {
      accessorKey: "status",
      header: msg("ledger.col.status"),
      cell: ({ row }) => <PostingBadge record={row.original} />,
    },
  ];
  return (
    <>
      <PageHeader
        title={msg("menu.inv.stock_documents")}
        description={msg("stock.documents.intro")}
        actions={
          mayAdd.length > 0 && (
            <Menu
              trigger={
                <Button>
                  <Plus aria-hidden />
                  {msg("stock.newDocument")}
                </Button>
              }
            >
              {mayAdd.map((k) => {
                const { icon: Icon, path } = kinds[k];
                return (
                  <MenuItem key={k} onSelect={() => open(path)}>
                    <Icon aria-hidden />
                    {msg(`stock.new.${k}`)}
                  </MenuItem>
                );
              })}
            </Menu>
          )
        }
      />
      <QueryState query={documents}>
        {(rows) => (
          <DataTable
            label={msg("menu.inv.stock_documents")}
            columns={columns}
            rows={rows.filter(views[view])}
            rowId={(d) => d.id}
            onRowClick={(d) => open(`${paths.documents}/${d.id}`)}
            toolbar={
              <>
                <Select
                  aria-label={msg("stock.what")}
                  value={kind}
                  onChange={(e) => setKind(e.target.value as AnyStockKind | "")}
                >
                  <option value="">{msg("stock.allKinds")}</option>
                  {[...allKinds, "Arrival" as const, "CostChange" as const].map((k) => (
                    <option key={k} value={k}>
                      {msg(`stock.kinds.${k}`)}
                    </option>
                  ))}
                </Select>
                <Select
                  aria-label={msg("common.show")}
                  value={view}
                  onChange={(e) => setView(e.target.value as View)}
                >
                  {(Object.keys(views) as View[]).map((v) => (
                    <option key={v} value={v}>
                      {msg(`stock.view.${v}`)}
                    </option>
                  ))}
                </Select>
              </>
            }
            empty={<EmptyState title={msg("stock.documents.empty")} />}
          />
        )}
      </QueryState>
    </>
  );
}
