"use client";

import { useQuery } from "@tanstack/react-query";
import { QueryState } from "@/components/query-state";
import { type Column, DataTable, EmptyState, PageHeader } from "@/components/ui";
import { useWorkspace } from "@/components/workspace/workspace";
import { attendanceApi, type WorkPlace } from "@/lib/api/hr/attendance";
import { msg } from "@/lib/i18n/msg";
import { paths } from "./shared";

export const usePlaces = () => useQuery({ queryKey: ["hr", "places"], queryFn: attendanceApi.places });

const columns: Column<WorkPlace>[] = [
  { accessorKey: "name", header: msg("hr.place.name"), meta: { primary: true } },
  { accessorKey: "code", header: msg("hr.place.code") },
];

/** Which work place this tablet or television stands at. */
export default function ClockScreensScreen() {
  const { open } = useWorkspace();
  const places = usePlaces();
  return (
    <>
      <PageHeader title={msg("menu.hr.clock_screen")} description={msg("hr.clockScreen.intro")} />
      <QueryState query={places}>
        {(all) => (
          <DataTable
            label={msg("hr.places")}
            columns={columns}
            rows={all.filter((p) => p.isActive)}
            rowId={(p) => p.code}
            onRowClick={(p) => open(`${paths.screens}/${encodeURIComponent(p.code)}`)}
            preview={false}
            empty={<EmptyState title={msg("hr.places.empty")} />}
          />
        )}
      </QueryState>
    </>
  );
}
