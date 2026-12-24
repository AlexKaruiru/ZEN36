"use client";

import { useQuery } from "@tanstack/react-query";
import { useEffect, useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { QueryState } from "@/components/query-state";
import { Button, Card, CardBody, Facts, PageHeader, type Tab, Tabs, toast } from "@/components/ui";
import { useCan, useScreenTab, useWorkspace } from "@/components/workspace/workspace";
import { type Project, type ProjectStatus, projectsApi } from "@/lib/api/projects/projects";
import { formatDate, formatMoney, formatNumber } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { ProjectDialog } from "./project-dialog";
import { Costs, Invoices, Milestones, ProjectTime, Tasks, Team } from "./project-parts";
import { billingText, ProjectBadge, paths, refresh, Used } from "./shared";

export default function ProjectScreen() {
  const code = useScreenTab().params.code ?? "";
  const project = useQuery({
    queryKey: ["prj", "project", code],
    queryFn: () => projectsApi.project(code),
  });
  return <QueryState query={project}>{(p) => <ProjectPage project={p} />}</QueryState>;
}

/** Where a project can go next, the usual step last (the main button). */
const next: Record<ProjectStatus, ProjectStatus[]> = {
  Active: ["OnHold", "Completed"],
  OnHold: ["Completed", "Active"],
  Completed: ["Active", "Closed"],
  Closed: [],
};

function ProjectPage({ project }: { project: Project }) {
  const { setTitle } = useScreenTab();
  useEffect(() => setTitle(project.name), [setTitle, project.name]);
  const { open } = useWorkspace();
  const canManage = useCan("prj.projects.manage");
  const canBill = useCan("prj.billing");
  const logs = useCan("prj.time.log");
  const approves = useCan("prj.time.approve");
  const [editing, setEditing] = useState(false);
  const [moving, setMoving] = useState<ProjectStatus | null>(null);
  const billed = project.billing !== "NonBillable";
  const tabs: (Tab | false)[] = [
    { id: "tasks", label: msg("prj.tasks"), content: <Tasks project={project} /> },
    { id: "team", label: msg("prj.team"), content: <Team project={project} /> },
    project.billing === "FixedPrice" && {
      id: "milestones",
      label: msg("prj.milestones"),
      content: <Milestones project={project} />,
    },
    (logs || approves) && {
      id: "time",
      label: msg("menu.prj.time"),
      content: <ProjectTime project={project} />,
    },
    { id: "costs", label: msg("prj.costs"), content: <Costs project={project} /> },
    billed && { id: "invoices", label: msg("prj.invoices"), content: <Invoices code={project.code} /> },
  ];
  return (
    <>
      <PageHeader
        title={
          <span className="flex items-center gap-3">
            {project.name}
            <ProjectBadge status={project.status} />
          </span>
        }
        description={project.code}
        actions={
          <>
            {canManage &&
              next[project.status].map((s) => (
                <Button key={s} variant="secondary" onClick={() => setMoving(s)}>
                  {msg(`prj.move.${s}`)}
                </Button>
              ))}
            {canManage && project.status !== "Closed" && (
              <Button variant="secondary" onClick={() => setEditing(true)}>
                {msg("common.edit")}
              </Button>
            )}
            {canBill && billed && project.unbilled > 0 && (
              <Button onClick={() => open(`${paths.billing}/${project.code}`)}>{msg("prj.bill")}</Button>
            )}
          </>
        }
      />
      <div className="space-y-6">
        <Card>
          <CardBody>
            <Facts
              items={[
                { label: msg("prj.customer"), value: project.customerName },
                { label: msg("prj.manager"), value: project.manager },
                { label: msg("prj.billedBy"), value: billingText(project.billing) },
                {
                  label: msg("prj.contractValue"),
                  value: project.contractValue > 0 && formatMoney(project.contractValue),
                },
                {
                  label: msg("prj.hours"),
                  value: <Used used={project.hours} budget={project.budgetHours} format={formatNumber} />,
                },
                {
                  label: msg("prj.cost"),
                  value: <Used used={project.cost} budget={project.budgetCost} format={formatMoney} />,
                },
                { label: msg("prj.billed"), value: billed && formatMoney(project.billed) },
                { label: msg("prj.toBill"), value: billed && formatMoney(project.unbilled) },
                { label: msg("prj.starts"), value: formatDate(project.startDate) },
                { label: msg("prj.ends"), value: project.endDate && formatDate(project.endDate) },
                { label: msg("prj.branch"), value: project.branch },
              ]}
            />
          </CardBody>
        </Card>
        <Tabs tabs={tabs.filter((t) => t !== false)} />
      </div>
      {editing && <ProjectDialog project={project} onClose={() => setEditing(false)} />}
      {moving && (
        <ActionDialog
          open
          onClose={() => setMoving(null)}
          title={`${msg(`prj.move.${moving}`)}: ${project.name}?`}
          description={msg(`prj.moveBody.${moving}`)}
          submitLabel={msg(`prj.move.${moving}`)}
          danger={moving === "Closed"}
          action={() => projectsApi.setStatus(project.code, moving)}
          refresh={refresh}
          onDone={(p) => toast.success(msg("party.saved", { name: p.name }))}
        />
      )}
    </>
  );
}
