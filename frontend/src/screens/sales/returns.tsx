"use client";

import { useQuery } from "@tanstack/react-query";
import { QueryState } from "@/components/query-state";
import { DataTable, EmptyState, PageHeader } from "@/components/ui";
import { useWorkspace } from "@/components/workspace/workspace";
import { sellingApi } from "@/lib/api/sales/selling";
import { msg } from "@/lib/i18n/msg";
import { paths, returnColumns } from "./shared";

const columns = returnColumns();

export default function ReturnsScreen() {
  const { open } = useWorkspace();
  const returns = useQuery({ queryKey: ["sales", "returns"], queryFn: () => sellingApi.returns() });
  return (
    <>
      <PageHeader title={msg("menu.sales.returns")} description={msg("srt.intro")} />
      <QueryState query={returns}>
        {(rows) => (
          <DataTable
            label={msg("menu.sales.returns")}
            columns={columns}
            rows={rows}
            rowId={(r) => r.id}
            onRowClick={(r) => open(`${paths.returns}/${r.id}`)}
            empty={<EmptyState title={msg("srt.empty")} />}
          />
        )}
      </QueryState>
    </>
  );
}
