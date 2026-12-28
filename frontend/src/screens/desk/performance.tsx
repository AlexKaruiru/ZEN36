"use client";

import { keepPreviousData, useQuery } from "@tanstack/react-query";
import { useState } from "react";
import { QueryState } from "@/components/query-state";
import { type Column, DataTable, DateRange, EmptyState, PageHeader } from "@/components/ui";
import { deskApi, type Performance } from "@/lib/api/desk/desk";
import { endOfMonth, formatNumber, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";

type Figure = Exclude<keyof Performance, "person" | "name">;
const figure = (key: Figure, header: string): Column<Performance> => ({
  accessorKey: key,
  header,
  enableGlobalFilter: false,
  meta: { numeric: true },
  cell: ({ row }) => {
    const value = row.original[key];
    return value === null ? "–" : formatNumber(value);
  },
});

const columns: Column<Performance>[] = [
  figure("rank", msg("desk.rank")),
  { accessorKey: "name", header: msg("desk.person"), meta: { primary: true } },
  figure("solved", msg("desk.solved")),
  figure("onTime", msg("desk.onTime")),
  figure("late", msg("desk.lateCount")),
  figure("onTimePercent", msg("desk.onTimePercent")),
  figure("answerHours", msg("desk.answerHours")),
  figure("solveHours", msg("desk.solveHours")),
  figure("reopened", msg("desk.reopened")),
  figure("openNow", msg("desk.openNow")),
  figure("lateNow", msg("desk.lateNow")),
];

export default function DeskPerformanceScreen() {
  const [range, setRange] = useState(() => ({ from: `${today().slice(0, 7)}-01`, to: endOfMonth(today()) }));
  const people = useQuery({
    queryKey: ["desk", "performance", range],
    queryFn: () => deskApi.performance(range),
    placeholderData: keepPreviousData,
  });
  return (
    <>
      <PageHeader title={msg("menu.desk.performance")} description={msg("desk.performance.intro")} />
      <QueryState query={people}>
        {(rows) => (
          <DataTable
            label={msg("menu.desk.performance")}
            columns={columns}
            rows={rows}
            rowId={(p) => p.person}
            toolbar={<DateRange value={range} onChange={(r) => r.from && r.to && setRange(r)} />}
            empty={<EmptyState title={msg("desk.performance.empty")} />}
          />
        )}
      </QueryState>
    </>
  );
}
