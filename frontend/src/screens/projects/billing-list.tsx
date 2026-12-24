"use client";

import { useQuery } from "@tanstack/react-query";
import { useState } from "react";
import { QueryState } from "@/components/query-state";
import { type Column, DataTable, EmptyState, PageHeader, Select } from "@/components/ui";
import { useWorkspace } from "@/components/workspace/workspace";
import { projectsApi } from "@/lib/api/projects/projects";
import type { components } from "@/lib/api/schema";
import { formatMoney } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { billingText, paths } from "./shared";

type Row = components["schemas"]["BillingSummaryDto"];

const amount = (key: "billed" | "unbilled", header: string): Column<Row> => ({
  accessorKey: key,
  header,
  enableGlobalFilter: false,
  meta: { numeric: true },
  cell: ({ row }) => formatMoney(row.original[key]),
});

const columns: Column<Row>[] = [
  { accessorKey: "name", header: msg("prj.project.one"), meta: { primary: true } },
  { accessorKey: "code", header: msg("ledger.col.code") },
  { accessorKey: "customerName", header: msg("prj.customer") },
  { id: "billing", accessorFn: (p) => billingText(p.billing), header: msg("prj.billedBy") },
  amount("billed", msg("prj.billed")),
  amount("unbilled", msg("prj.toBill")),
];

export default function ProjectBillingListScreen() {
  const { open } = useWorkspace();
  const [all, setAll] = useState(false);
  const projects = useQuery({ queryKey: ["prj", "billing"], queryFn: projectsApi.billingList });
  return (
    <>
      <PageHeader title={msg("menu.prj.billing")} description={msg("prj.billing.intro")} />
      <QueryState query={projects}>
        {(rows) => (
          <DataTable
            label={msg("menu.prj.billing")}
            columns={columns}
            rows={rows.filter((p) => all || p.unbilled > 0)}
            rowId={(p) => p.code}
            onRowClick={(p) => open(`${paths.billing}/${p.code}`)}
            toolbar={
              <Select
                aria-label={msg("common.show")}
                value={all ? "all" : "ready"}
                onChange={(e) => setAll(e.target.value === "all")}
              >
                <option value="ready">{msg("prj.billing.ready")}</option>
                <option value="all">{msg("prj.billing.all")}</option>
              </Select>
            }
            empty={<EmptyState title={msg("prj.billing.empty")} />}
          />
        )}
      </QueryState>
    </>
  );
}
