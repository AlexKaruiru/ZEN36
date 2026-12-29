"use client";

import { useQuery } from "@tanstack/react-query";
import { useState } from "react";
import { QueryState } from "@/components/query-state";
import {
  Badge,
  Calendar,
  type Column,
  DataTable,
  EmptyState,
  type Layout,
  LayoutSwitch,
  PageHeader,
  Select,
  useCalendar,
} from "@/components/ui";
import { useWorkspace } from "@/components/workspace/workspace";
import { legalApi, type Reminder } from "@/lib/api/legal/legal";
import { msg } from "@/lib/i18n/msg";
import { DueDate, paths } from "./shared";

const pages: Record<Reminder["kind"], string> = {
  ContractNotice: paths.contracts,
  Obligation: paths.obligations,
  CaseAction: paths.cases,
};

const columns: Column<Reminder>[] = [
  { accessorKey: "title", header: msg("legal.title"), meta: { primary: true } },
  { accessorKey: "number", header: msg("ledger.col.number") },
  {
    id: "kind",
    accessorFn: (r) => msg(`legal.reminder.${r.kind}`),
    header: msg("legal.reminder.what"),
  },
  { accessorKey: "detail", header: msg("legal.reminder.detail") },
  {
    accessorKey: "dueDate",
    header: msg("legal.reminder.by"),
    enableGlobalFilter: false,
    cell: ({ row: { original: r } }) => (
      <span className="inline-flex items-center gap-2">
        <DueDate date={r.dueDate} late={r.overdue} />
        {r.overdue && (
          <Badge tone="danger" aria-hidden>
            {msg("legal.late")}
          </Badge>
        )}
      </span>
    ),
  },
];

export default function RemindersScreen() {
  const { open } = useWorkspace();
  const [days, setDays] = useState<number>();
  const [layout, setLayout] = useState<Layout>("list");
  const calendar = useCalendar();
  const ahead = layout === "calendar" ? 365 : days;
  const reminders = useQuery({
    queryKey: ["legal", "reminders", ahead],
    queryFn: () => legalApi.reminders(ahead),
  });
  const page = (r: Reminder) => `${pages[r.kind]}/${r.id}`;
  const layouts = <LayoutSwitch value={layout} onChange={setLayout} />;
  return (
    <>
      <PageHeader title={msg("menu.legal.reminders")} description={msg("legal.reminders.intro")} />
      <QueryState query={reminders}>
        {(all) =>
          layout === "calendar" ? (
            <Calendar
              label={msg("menu.legal.reminders")}
              items={all.map((r) => ({
                id: `${r.kind} ${r.id}`,
                title: r.title,
                detail: [msg(`legal.reminder.${r.kind}`), r.number, r.detail].filter(Boolean).join(" · "),
                from: r.dueDate,
                tone: r.overdue ? "danger" : "primary",
                onOpen: () => open(page(r)),
              }))}
              toolbar={layouts}
              {...calendar.props}
            />
          ) : (
            <DataTable
              label={msg("menu.legal.reminders")}
              columns={columns}
              rows={all}
              rowId={(r) => `${r.kind} ${r.id}`}
              onRowClick={(r) => open(page(r))}
              toolbar={
                <>
                  <Select
                    aria-label={msg("common.show")}
                    value={days ?? ""}
                    onChange={(e) => setDays(Number(e.target.value) || undefined)}
                  >
                    <option value="">{msg("legal.reminders.usual")}</option>
                    {[7, 30, 90, 365].map((d) => (
                      <option key={d} value={d}>
                        {msg("legal.reminders.days", { count: d })}
                      </option>
                    ))}
                  </Select>
                  {layouts}
                </>
              }
              empty={<EmptyState title={msg("legal.reminders.empty")} />}
            />
          )
        }
      </QueryState>
    </>
  );
}
