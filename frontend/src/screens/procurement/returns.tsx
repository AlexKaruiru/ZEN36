"use client";

import { useQuery } from "@tanstack/react-query";
import { QueryState } from "@/components/query-state";
import { DataTable, EmptyState, PageHeader } from "@/components/ui";
import { useWorkspace } from "@/components/workspace/workspace";
import { purchasingApi } from "@/lib/api/procurement/purchasing";
import { msg } from "@/lib/i18n/msg";
import { paths, returnColumns } from "./shared";

const columns = returnColumns();

export default function ReturnsScreen() {
  const { open } = useWorkspace();
  const returns = useQuery({ queryKey: ["proc", "returns"], queryFn: () => purchasingApi.returns() });
  return (
    <>
      <PageHeader title={msg("menu.proc.returns")} description={msg("prt.intro")} />
      <QueryState query={returns}>
        {(rows) => (
          <DataTable
            label={msg("menu.proc.returns")}
            columns={columns}
            rows={rows}
            rowId={(r) => r.id}
            onRowClick={(r) => open(`${paths.returns}/${r.id}`)}
            empty={<EmptyState title={msg("prt.empty")} />}
          />
        )}
      </QueryState>
    </>
  );
}
