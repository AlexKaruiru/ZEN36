"use client";

import { useState } from "react";
import { QueryState } from "@/components/query-state";
import { type Column, DataTable, EmptyState, PageHeader, Select } from "@/components/ui";
import { useWorkspace } from "@/components/workspace/workspace";
import type { Report } from "@/lib/api/reports/reports";
import { msg } from "@/lib/i18n/msg";
import { moduleName } from "@/lib/screens";
import { paths, useReports } from "./shared";

const columns: Column<Report>[] = [
  { accessorKey: "name", header: msg("rpt.report"), meta: { primary: true } },
  { id: "module", accessorFn: (r) => moduleName(r.module), header: msg("rpt.module") },
  { accessorKey: "description", header: msg("rpt.shows"), enableSorting: false },
];

/** Every report the user may run, of all the modules that are switched on. */
export default function ReportCatalogueScreen() {
  const { open } = useWorkspace();
  const [module, setModule] = useState("");
  const reports = useReports();
  return (
    <>
      <PageHeader title={msg("menu.rpt.reports")} description={msg("rpt.catalogue.intro")} />
      <QueryState query={reports}>
        {(all) => (
          <DataTable
            label={msg("menu.rpt.reports")}
            columns={columns}
            rows={all.filter((r) => !module || r.module === module)}
            rowId={(r) => r.code}
            onRowClick={(r) => open(paths.report(r.code))}
            pageSize={50}
            toolbar={
              <Select
                aria-label={msg("rpt.module")}
                value={module}
                onChange={(e) => setModule(e.target.value)}
              >
                <option value="">{msg("rpt.allModules")}</option>
                {[...new Set(all.map((r) => r.module))].map((m) => (
                  <option key={m} value={m}>
                    {moduleName(m)}
                  </option>
                ))}
              </Select>
            }
            empty={<EmptyState title={msg("rpt.catalogue.empty")} />}
          />
        )}
      </QueryState>
    </>
  );
}
