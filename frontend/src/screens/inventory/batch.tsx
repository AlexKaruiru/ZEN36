"use client";

import { useQuery } from "@tanstack/react-query";
import { useEffect } from "react";
import { ExpiryBadge } from "@/components/inventory/expiry-badge";
import { useBatches, useItems, useWarehouseNames } from "@/components/inventory/pickers";
import { QueryState } from "@/components/query-state";
import { Card, CardBody, type Column, DataTable, Facts, PageHeader, Section } from "@/components/ui";
import { useScreenTab, useWorkspace } from "@/components/workspace/workspace";
import { type BatchMove, stockApi } from "@/lib/api/inventory/stock";
import { formatDate, formatNumber } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { paths } from "./shared";

/** One batch for a recall: the supplier it came from and every customer it went to. */
export default function BatchScreen() {
  const { params, setTitle } = useScreenTab();
  const { open } = useWorkspace();
  const itemCode = decodeURIComponent(params.code ?? "");
  const batch = decodeURIComponent(params.batch ?? "");
  useEffect(() => setTitle(batch), [setTitle, batch]);
  const { data: items = [] } = useItems();
  const { data: held } = useBatches({ itemCode, includeZero: true });
  const names = useWarehouseNames();
  const moves = useQuery({
    queryKey: ["inv", "batch-moves", itemCode, batch],
    queryFn: () => stockApi.batchMoves(itemCode, batch),
  });
  const item = items.find((i) => i.code === itemCode);
  const places = held?.filter((b) => b.batch === batch) ?? [];
  const [first] = places;
  const columns: Column<BatchMove>[] = [
    { accessorKey: "documentNumber", header: msg("ledger.col.number"), meta: { primary: true } },
    {
      accessorKey: "date",
      header: msg("ledger.journal.date"),
      cell: ({ row }) => formatDate(row.original.date),
    },
    { id: "kind", accessorFn: (m) => msg(`stock.kind.${m.kind}`), header: msg("stock.what") },
    {
      accessorKey: "party",
      header: msg("batch.party"),
      cell: ({ row }) => row.original.party,
    },
    { accessorKey: "reference", header: msg("ledger.journal.reference") },
    {
      id: "warehouse",
      accessorFn: (m) => names.get(m.warehouseCode) ?? m.warehouseCode,
      header: msg("stock.warehouse"),
    },
    {
      accessorKey: "quantity",
      header: msg("doc.quantity"),
      meta: { numeric: true },
      cell: ({ row: { original: m } }) => `${m.quantity > 0 ? "+" : ""}${formatNumber(m.quantity)}`,
    },
  ];
  return (
    <>
      <PageHeader
        title={
          <span className="flex items-center gap-3">
            {batch}
            {first && <ExpiryBadge daysLeft={first.daysLeft} />}
          </span>
        }
        description={item?.name ?? itemCode}
      />
      <div className="space-y-8">
        <Card>
          <CardBody>
            <Facts
              items={[
                {
                  label: msg("batch.expires"),
                  value: first && (first.expiryDate ? formatDate(first.expiryDate) : msg("batch.noExpiry")),
                },
                ...places.map((p) => ({
                  label: names.get(p.warehouseCode) ?? p.warehouseCode,
                  value: `${formatNumber(p.quantity)} ${p.unit}`,
                })),
              ]}
            />
          </CardBody>
        </Card>
        <Section title={msg("batch.trace")}>
          <QueryState query={moves}>
            {(rows) => (
              <DataTable
                label={msg("batch.trace")}
                columns={columns}
                rows={rows}
                rowId={(m) => `${m.documentId} ${m.warehouseCode}`}
                onRowClick={(m) => open(`${paths.documents}/${m.documentId}`)}
              />
            )}
          </QueryState>
        </Section>
      </div>
    </>
  );
}
