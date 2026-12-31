"use client";

import { useQuery } from "@tanstack/react-query";
import { useState } from "react";
import { QueryState } from "@/components/query-state";
import { type Column, DataTable, EmptyState, PageHeader, Select } from "@/components/ui";
import { useCan, useWorkspace } from "@/components/workspace/workspace";
import { posApi, type Shift } from "@/lib/api/pos/pos";
import { formatDateTime } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { Difference, moneyOrNot, paths, ShiftBadge } from "./shared";

const views = {
  all: () => true,
  open: (s: Shift) => s.status === "Open",
  toCount: (s: Shift) => s.status === "Counting",
  difference: (s: Shift) => Boolean(s.variance),
  refused: (s: Shift) => s.status === "Closed" && !s.posted,
};
type View = keyof typeof views;

const columns: Column<Shift>[] = [
  { accessorKey: "number", header: msg("ledger.col.number"), meta: { primary: true } },
  { accessorKey: "tillCode", header: msg("till.one") },
  { accessorKey: "cashier", header: msg("shift.cashier") },
  {
    accessorKey: "openedAt",
    header: msg("shift.openedAt"),
    enableGlobalFilter: false,
    cell: ({ row }) => formatDateTime(row.original.openedAt),
  },
  {
    accessorKey: "grossSales",
    header: msg("shift.gross"),
    meta: { numeric: true },
    cell: ({ row }) => moneyOrNot(row.original.grossSales),
  },
  {
    accessorKey: "variance",
    header: msg("shift.difference"),
    meta: { numeric: true },
    cell: ({ row }) => <Difference variance={row.original.variance} />,
  },
  {
    accessorKey: "status",
    header: msg("ledger.col.status"),
    enableGlobalFilter: false,
    cell: ({ row }) => <ShiftBadge shift={row.original} />,
  },
];

export default function ShiftsScreen() {
  const { open } = useWorkspace();
  const seesAll = useCan("pos.shifts.view_all");
  const [view, setView] = useState<View>("all");
  const shifts = useQuery({ queryKey: ["pos", "shifts"], queryFn: () => posApi.shifts() });
  return (
    <>
      <PageHeader
        title={msg("menu.pos.shifts")}
        description={msg(seesAll ? "shift.intro" : "shift.introOwn")}
      />
      <QueryState query={shifts}>
        {(rows) => (
          <DataTable
            label={msg("menu.pos.shifts")}
            columns={columns}
            rows={rows.filter(views[view])}
            rowId={(s) => s.id}
            onRowClick={(s) => open(`${paths.shifts}/${s.id}`)}
            toolbar={
              <Select
                aria-label={msg("common.show")}
                value={view}
                onChange={(e) => setView(e.target.value as View)}
              >
                {(Object.keys(views) as View[]).map((v) => (
                  <option key={v} value={v}>
                    {msg(`shift.view.${v}`)}
                  </option>
                ))}
              </Select>
            }
            empty={<EmptyState title={msg(view === "all" ? "shift.empty" : "shift.noneInView")} />}
          />
        )}
      </QueryState>
    </>
  );
}
