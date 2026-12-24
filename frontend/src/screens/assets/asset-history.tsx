"use client";

import { useQuery } from "@tanstack/react-query";
import { posting } from "@/components/journal-records";
import { PostingBadge } from "@/components/posting";
import { QueryState } from "@/components/query-state";
import { type Column, DataTable, EmptyState } from "@/components/ui";
import { useWorkspace } from "@/components/workspace/workspace";
import { type AssetTransfer, assetsApi, type ScheduleRow } from "@/lib/api/fa/assets";
import { formatDate, formatMoney, formatMonth } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { paths } from "./shared";

const scheduleAmount = (
  key: "charge" | "accumulated" | "netBookValue",
  header: string,
): Column<ScheduleRow> => ({
  accessorKey: key,
  header,
  meta: { numeric: true },
  cell: ({ row }) => formatMoney(row.original[key]),
});
const scheduleColumns: Column<ScheduleRow>[] = [
  {
    accessorKey: "month",
    header: msg("asset.month"),
    meta: { primary: true },
    cell: ({ row }) => formatMonth(row.original.month),
  },
  scheduleAmount("charge", msg("asset.charge")),
  scheduleAmount("accumulated", msg("asset.accumulated")),
  scheduleAmount("netBookValue", msg("asset.bookValue")),
];

/** The months still to come. */
export function Schedule({ id }: { id: string }) {
  const schedule = useQuery({ queryKey: ["fa", "schedule", id], queryFn: () => assetsApi.schedule(id) });
  return (
    <QueryState query={schedule}>
      {(rows) => (
        <DataTable
          label={msg("asset.schedule")}
          columns={scheduleColumns}
          rows={rows}
          rowId={(r) => r.month}
          searchable={false}
          pageSize={12}
          empty={<EmptyState title={msg("asset.fullyDepreciated")} />}
        />
      )}
    </QueryState>
  );
}

/** Its additions, revaluations and write-downs, and how it left. */
async function loadChanges(id: string) {
  const [adjustments, disposals] = await Promise.all([assetsApi.adjustments(id), assetsApi.disposals()]);
  return [
    ...disposals
      .filter((d) => d.assetId === id)
      .map((d) => ({
        ...posting(d),
        what: msg("asset.disposal"),
        date: d.disposalDate,
        amount: d.proceeds,
        path: `${paths.disposals}/${d.id}`,
      })),
    ...adjustments.map((a) => ({
      ...posting(a),
      what: msg(`asset.kind.${a.kind}`),
      path: `${paths.adjustments}/${a.id}`,
    })),
  ];
}
type Change = Awaited<ReturnType<typeof loadChanges>>[number];

const changeColumns: Column<Change>[] = [
  { accessorKey: "what", header: msg("asset.kind"), meta: { primary: true } },
  { accessorKey: "number", header: msg("ledger.col.number") },
  {
    accessorKey: "date",
    header: msg("ledger.journal.date"),
    cell: ({ row }) => formatDate(row.original.date),
  },
  { accessorKey: "reason", header: msg("approval.reason") },
  {
    accessorKey: "amount",
    header: msg("doc.amount"),
    meta: { numeric: true },
    cell: ({ row }) => formatMoney(row.original.amount),
  },
  {
    accessorKey: "status",
    header: msg("ledger.col.status"),
    cell: ({ row }) => <PostingBadge record={row.original} />,
  },
];

export function Changes({ id }: { id: string }) {
  const { open } = useWorkspace();
  const changes = useQuery({ queryKey: ["fa", "changes", id], queryFn: () => loadChanges(id) });
  return (
    <QueryState query={changes}>
      {(rows) => (
        <DataTable
          label={msg("asset.changes")}
          columns={changeColumns}
          rows={rows}
          rowId={(r) => r.id}
          onRowClick={(r) => open(r.path)}
          searchable={false}
          empty={<EmptyState title={msg("asset.noChanges")} />}
        />
      )}
    </QueryState>
  );
}

const locationColumns: Column<AssetTransfer>[] = [
  {
    accessorKey: "toLocation",
    header: msg("asset.to"),
    meta: { primary: true },
    cell: ({ row }) => row.original.toLocation ?? msg("common.none"),
  },
  { accessorKey: "fromLocation", header: msg("common.from") },
  {
    accessorKey: "date",
    header: msg("ledger.journal.date"),
    cell: ({ row }) => formatDate(row.original.date),
  },
  { accessorKey: "reason", header: msg("approval.reason") },
  { accessorKey: "createdBy", header: msg("asset.movedBy") },
];

/** Every move, newest first. */
export function Locations({ id }: { id: string }) {
  const transfers = useQuery({ queryKey: ["fa", "transfers", id], queryFn: () => assetsApi.transfers(id) });
  return (
    <QueryState query={transfers}>
      {(rows) => (
        <DataTable
          label={msg("asset.locations")}
          columns={locationColumns}
          rows={[...rows].reverse()}
          rowId={(r) => r.id}
          searchable={false}
          empty={<EmptyState title={msg("asset.neverMoved")} />}
        />
      )}
    </QueryState>
  );
}
