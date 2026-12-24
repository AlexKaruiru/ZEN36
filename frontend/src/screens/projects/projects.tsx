"use client";

import { useQuery } from "@tanstack/react-query";
import { Plus } from "lucide-react";
import { useState } from "react";
import { QueryState } from "@/components/query-state";
import { Button, type Column, DataTable, EmptyState, PageHeader, Select } from "@/components/ui";
import { useCan, useWorkspace } from "@/components/workspace/workspace";
import { type ProjectSummary, projectsApi } from "@/lib/api/projects/projects";
import { msg } from "@/lib/i18n/msg";
import { ProjectDialog } from "./project-dialog";
import { billingText, ProjectBadge, paths } from "./shared";

const columns: Column<ProjectSummary>[] = [
  { accessorKey: "name", header: msg("ledger.col.name"), meta: { primary: true } },
  { accessorKey: "code", header: msg("ledger.col.code") },
  { accessorKey: "customerName", header: msg("prj.customer") },
  { accessorKey: "manager", header: msg("prj.manager") },
  { id: "billing", accessorFn: (p) => billingText(p.billing), header: msg("prj.billedBy") },
  {
    accessorKey: "status",
    header: msg("ledger.col.status"),
    enableGlobalFilter: false,
    cell: ({ row }) => <ProjectBadge status={row.original.status} />,
  },
];

const running = (p: ProjectSummary) => p.status === "Active" || p.status === "OnHold";
const views = {
  running,
  mine: (p: ProjectSummary, me: string) => running(p) && p.manager.toLowerCase() === me.toLowerCase(),
  finished: (p: ProjectSummary) => !running(p),
  all: () => true,
};
type View = keyof typeof views;

export default function ProjectsScreen() {
  const { open, userName } = useWorkspace();
  const canManage = useCan("prj.projects.manage");
  const [view, setView] = useState<View>("running");
  const [adding, setAdding] = useState(false);
  const projects = useQuery({ queryKey: ["prj", "projects"], queryFn: projectsApi.projects });
  return (
    <>
      <PageHeader
        title={msg("menu.prj.projects")}
        description={msg("prj.projects.intro")}
        actions={
          canManage && (
            <Button onClick={() => setAdding(true)}>
              <Plus aria-hidden />
              {msg("prj.project.new")}
            </Button>
          )
        }
      />
      <QueryState query={projects}>
        {(all) => (
          <DataTable
            label={msg("menu.prj.projects")}
            columns={columns}
            rows={all.filter((p) => views[view](p, userName))}
            rowId={(p) => p.code}
            onRowClick={(p) => open(`${paths.projects}/${p.code}`)}
            toolbar={
              <Select
                aria-label={msg("common.show")}
                value={view}
                onChange={(e) => setView(e.target.value as View)}
              >
                {(Object.keys(views) as View[]).map((v) => (
                  <option key={v} value={v}>
                    {msg(`prj.view.${v}`)}
                  </option>
                ))}
              </Select>
            }
            empty={<EmptyState title={msg(all.length ? "records.noneInView" : "prj.projects.empty")} />}
          />
        )}
      </QueryState>
      {adding && (
        <ProjectDialog
          onClose={() => setAdding(false)}
          onSaved={(p) => open(`${paths.projects}/${p.code}`)}
        />
      )}
    </>
  );
}
