"use client";

import { useQuery } from "@tanstack/react-query";
import { useState } from "react";
import { QueryState } from "@/components/query-state";
import {
  Button,
  Calendar,
  type Column,
  DataTable,
  EmptyState,
  type Layout,
  LayoutSwitch,
  PageHeader,
  Select,
  useCalendar,
  YearSelect,
} from "@/components/ui";
import { useCan, useWorkspace } from "@/components/workspace/workspace";
import { type CalendarEntry, taxApi } from "@/lib/api/tax/tax";
import { formatDate, formatMoney, formatMonth, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { KenyaDialog } from "./obligations";
import { FilingBadge, filingTone, keyOf, monthOf, paths, useObligations } from "./shared";

const columns: Column<CalendarEntry>[] = [
  { accessorKey: "name", header: msg("filing.tax"), meta: { primary: true } },
  {
    accessorKey: "period",
    header: msg("filing.for"),
    cell: ({ row }) => formatMonth(monthOf(row.original.period)),
  },
  {
    accessorKey: "dueDate",
    header: msg("filing.due"),
    cell: ({ row }) => formatDate(row.original.dueDate),
  },
  {
    id: "payable",
    accessorFn: (c) => c.payable ?? "",
    header: msg("filing.toPay"),
    enableGlobalFilter: false,
    meta: { numeric: true },
    cell: ({ row: { original: c } }) =>
      c.payable == null ? (
        <span className="text-muted">{c.status !== "Upcoming" && msg("filing.notPrepared")}</span>
      ) : (
        formatMoney(c.payable)
      ),
  },
  {
    accessorKey: "status",
    header: msg("ledger.col.status"),
    enableGlobalFilter: false,
    cell: ({ row }) => <FilingBadge status={row.original.status} />,
  },
];

const views = {
  todo: (c: CalendarEntry) =>
    c.status === "Overdue" || c.status === "Due" || (c.status === "Filed" && (c.payable ?? 0) > 0),
  coming: (c: CalendarEntry) => c.status === "Upcoming",
  done: (c: CalendarEntry) => c.status === "Filed" || c.status === "Paid",
  all: () => true,
};
type View = keyof typeof views;

/** What to file and pay, and by when. "To do" looks a year back too: December is filed in January. */
export default function TaxCalendarScreen() {
  const { open } = useWorkspace();
  const canManage = useCan("tax.manage");
  const [view, setView] = useState<View>("todo");
  const [year, setYear] = useState(Number(today().slice(0, 4)));
  const [starting, setStarting] = useState(false);
  const [layout, setLayout] = useState<Layout>("list");
  const obligations = useObligations();
  const calendar = useQuery({
    queryKey: ["tax", "calendar", year, view === "todo"],
    queryFn: async () => {
      const years = view === "todo" ? [year - 1, year] : [year];
      return (await Promise.all(years.map(taxApi.calendar))).flat();
    },
    placeholderData: (before) => before, // no jumping while the year changes
  });
  return (
    <>
      <PageHeader
        title={msg("menu.tax.calendar")}
        description={msg("filing.calendar.intro")}
        actions={
          <Button variant="secondary" onClick={() => open(paths.obligations)}>
            {msg("filing.obligations")}
          </Button>
        }
      />
      <QueryState query={obligations}>
        {(taxes) =>
          taxes.length === 0 ? (
            <EmptyState
              title={msg("filing.obligations.empty")}
              action={canManage && <Button onClick={() => setStarting(true)}>{msg("filing.kenya")}</Button>}
            />
          ) : layout === "calendar" ? (
            <DueDays onLayout={setLayout} />
          ) : (
            <QueryState query={calendar}>
              {(entries) => (
                <DataTable
                  label={msg("menu.tax.calendar")}
                  columns={columns}
                  rows={entries
                    .filter(views[view])
                    .sort((a, b) => a.dueDate.localeCompare(b.dueDate) || a.name.localeCompare(b.name))}
                  rowId={(c) => `${c.obligationCode} ${c.period}`}
                  onRowClick={(c) => open(paths.return(keyOf(c)))}
                  toolbar={
                    <>
                      <Select
                        aria-label={msg("common.show")}
                        value={view}
                        onChange={(e) => setView(e.target.value as View)}
                      >
                        {(Object.keys(views) as View[]).map((v) => (
                          <option key={v} value={v}>
                            {msg(`filing.view.${v}`)}
                          </option>
                        ))}
                      </Select>
                      <YearSelect value={year} onChange={setYear} />
                      <LayoutSwitch value={layout} onChange={setLayout} />
                    </>
                  }
                  empty={
                    <EmptyState title={msg(view === "todo" ? "filing.nothingToDo" : "records.noneInView")} />
                  }
                />
              )}
            </QueryState>
          )
        }
      </QueryState>
      {starting && <KenyaDialog onClose={() => setStarting(false)} />}
    </>
  );
}

/** Each filing on the day it is due. */
function DueDays({ onLayout }: { onLayout: (layout: Layout) => void }) {
  const { open } = useWorkspace();
  const { range, props } = useCalendar();
  // What is due in January belongs to December: the year before counts as well.
  const last = Number(range.to.slice(0, 4));
  const entries = useQuery({
    queryKey: ["tax", "calendar", "due", last],
    queryFn: async () => (await Promise.all([last - 1, last].map(taxApi.calendar))).flat(),
    placeholderData: (before) => before,
  });
  return (
    <QueryState query={entries}>
      {(all) => (
        <Calendar
          label={msg("menu.tax.calendar")}
          items={all.map((c) => ({
            id: `${c.obligationCode} ${c.period}`,
            title: c.name,
            detail: [
              formatMonth(monthOf(c.period)),
              msg(`filing.status.${c.status}`),
              c.payable != null && formatMoney(c.payable),
            ]
              .filter(Boolean)
              .join(" · "),
            from: c.dueDate,
            tone: filingTone(c.status),
            onOpen: () => open(paths.return(keyOf(c))),
          }))}
          toolbar={<LayoutSwitch value="calendar" onChange={onLayout} />}
          {...props}
        />
      )}
    </QueryState>
  );
}
