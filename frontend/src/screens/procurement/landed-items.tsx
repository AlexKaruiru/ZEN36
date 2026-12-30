import { type Column, DataTable } from "@/components/ui";
import type { LandedCostItem } from "@/lib/api/procurement/purchasing";
import { formatMoney, formatNumber } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";

const money = (
  key: "value" | "share" | "unitCost" | "landedUnitCost",
  header: string,
): Column<LandedCostItem> => ({
  accessorKey: key,
  header,
  meta: { numeric: true },
  cell: ({ row }) => formatMoney(row.original[key]),
});
const columns: Column<LandedCostItem>[] = [
  { accessorKey: "description", header: msg("doc.line"), meta: { primary: true } },
  { accessorKey: "itemCode", header: msg("stock.item") },
  {
    accessorKey: "quantity",
    header: msg("doc.quantity"),
    meta: { numeric: true },
    cell: ({ row }) => formatNumber(row.original.quantity),
  },
  {
    accessorKey: "weight",
    header: msg("landed.weight"),
    meta: { numeric: true },
    cell: ({ row }) => row.original.weight !== null && formatNumber(row.original.weight),
  },
  money("value", msg("landed.bought")),
  money("share", msg("landed.share")),
  money("unitCost", msg("landed.before")),
  money("landedUnitCost", msg("landed.after")),
];

/** What each item bears of the costs, and what one of it costs before and after. */
export function LandedItems({ items }: { items: LandedCostItem[] }) {
  return (
    <DataTable
      label={msg("landed.items")}
      columns={columns}
      rows={items}
      rowId={(i) => i.itemCode}
      searchable={false}
      pageSize={100}
    />
  );
}
