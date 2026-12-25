"use client";

import { useQuery } from "@tanstack/react-query";
import { Plus } from "lucide-react";
import { QueryState } from "@/components/query-state";
import { Badge, Button, type Column, DataTable, EmptyState, PageHeader } from "@/components/ui";
import { useCan, useWorkspace } from "@/components/workspace/workspace";
import { schoolApi, type TimetableSummary } from "@/lib/api/school/school";
import { msg } from "@/lib/i18n/msg";
import { paths, useTerms } from "./shared";

export function TimetableBadge({ published }: { published: boolean }) {
  return (
    <Badge tone={published ? "success" : "warning"}>
      {msg(published ? "school.published" : "school.timetable.draft")}
    </Badge>
  );
}

export const useTimetables = () =>
  useQuery({ queryKey: ["school", "timetables"], queryFn: schoolApi.timetables });

export default function TimetablesScreen() {
  const { open } = useWorkspace();
  const canManage = useCan("edu.timetable.manage");
  const timetables = useTimetables();
  const { data: terms } = useTerms();
  const columns: Column<TimetableSummary>[] = [
    { accessorKey: "name", header: msg("ledger.col.name"), meta: { primary: true } },
    { accessorKey: "code", header: msg("ledger.col.code") },
    {
      id: "term",
      accessorFn: (t) => terms?.find((x) => x.code === t.termCode)?.name ?? t.termCode,
      header: msg("school.term"),
    },
    { accessorKey: "lessons", header: msg("school.lessons"), meta: { numeric: true } },
    {
      id: "missing",
      accessorFn: (t) => Math.max(0, t.required - t.lessons),
      header: msg("school.timetable.missing"),
      meta: { numeric: true },
    },
    {
      id: "published",
      accessorFn: (t) => msg(t.published ? "school.published" : "school.timetable.draft"),
      header: msg("ledger.col.status"),
      cell: ({ row }) => <TimetableBadge published={row.original.published} />,
    },
  ];
  return (
    <>
      <PageHeader
        title={msg("menu.edu.timetable")}
        description={msg("school.timetable.intro")}
        actions={
          canManage && (
            <Button onClick={() => open(`${paths.timetable}/new`)}>
              <Plus aria-hidden />
              {msg("school.timetable.new")}
            </Button>
          )
        }
      />
      <QueryState query={timetables}>
        {(all) => (
          <DataTable
            label={msg("menu.edu.timetable")}
            columns={columns}
            rows={all}
            rowId={(t) => t.code}
            onRowClick={(t) => open(`${paths.timetable}/${encodeURIComponent(t.code)}`)}
            searchable={all.length > 10}
            empty={<EmptyState title={msg("school.timetable.empty")} />}
          />
        )}
      </QueryState>
    </>
  );
}
