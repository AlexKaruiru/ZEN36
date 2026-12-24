"use client";

import type { ReactNode } from "react";
import { type Column, DataTable, EmptyState } from "@/components/ui";
import type { TimeEntry } from "@/lib/api/projects/projects";
import { formatDate, formatMoney, formatNumber } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { TimeBadge } from "./shared";

type Part = "project" | "person" | "value" | "status";

/** Time entries, with only the columns that say something new on that screen. */
export function TimeTable({
  entries,
  show,
  actions,
  toolbar,
  empty,
}: {
  entries: TimeEntry[];
  show: Part[];
  /** Buttons at the end of a row. */
  actions?: (entry: TimeEntry) => ReactNode;
  toolbar?: ReactNode;
  empty: string;
}) {
  const optional: Record<Part, Column<TimeEntry>> = {
    project: { accessorKey: "projectName", header: msg("prj.project.one") },
    person: { accessorKey: "person", header: msg("prj.person") },
    value: {
      id: "value",
      accessorFn: (t) => t.value ?? "",
      header: msg("prj.toBill"),
      enableGlobalFilter: false,
      meta: { numeric: true },
      cell: ({ row }) => (row.original.value ? formatMoney(row.original.value) : ""),
    },
    status: {
      accessorKey: "status",
      header: msg("ledger.col.status"),
      cell: ({ row: { original: t } }) => (
        <span className="space-y-1">
          <TimeBadge status={t.status} />
          {t.status === "Rejected" && <span className="block text-danger text-xs">{t.rejectReason}</span>}
        </span>
      ),
    },
  };
  const columns: Column<TimeEntry>[] = [
    {
      accessorKey: "date",
      header: msg("ledger.journal.date"),
      meta: { primary: true },
      cell: ({ row }) => <span className="whitespace-nowrap">{formatDate(row.original.date)}</span>,
    },
    ...(show.includes("person") ? [optional.person] : []),
    ...(show.includes("project") ? [optional.project] : []),
    { accessorKey: "taskName", header: msg("prj.task") },
    { accessorKey: "description", header: msg("prj.whatDone") },
    {
      accessorKey: "hours",
      header: msg("prj.hours"),
      enableGlobalFilter: false,
      meta: { numeric: true },
      cell: ({ row }) => formatNumber(row.original.hours),
    },
    ...(show.includes("value") ? [optional.value] : []),
    ...(show.includes("status") ? [optional.status] : []),
    ...(actions
      ? [
          {
            id: "actions",
            header: msg("common.action"),
            enableSorting: false,
            cell: ({ row }) => <span className="flex justify-end gap-2">{actions(row.original)}</span>,
          } satisfies Column<TimeEntry>,
        ]
      : []),
  ];
  return (
    <DataTable
      label={msg("menu.prj.time")}
      columns={columns}
      rows={entries}
      rowId={(t) => t.id}
      searchable={entries.length > 10}
      toolbar={toolbar}
      empty={<EmptyState title={empty} />}
    />
  );
}
