"use client";

import { useQuery } from "@tanstack/react-query";
import { type ReactNode, useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { QueryState } from "@/components/query-state";
import { Badge, Button, type Column, DataTable, EmptyState, toast } from "@/components/ui";
import { useCan } from "@/components/workspace/workspace";
import {
  type Milestone,
  type Project,
  type ProjectCost,
  type ProjectMember,
  type ProjectTask,
  projectsApi,
} from "@/lib/api/projects/projects";
import { formatDate, formatMoney, formatNumber, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { ProjectInvoices } from "./invoices-table";
import { CostDialog, MemberDialog, MilestoneDialog, TaskDialog } from "./part-dialogs";
import { MilestoneBadge, refresh, Used } from "./shared";
import { TimeTable } from "./time-table";

/** May this user change the project's plan? Not once it is closed. */
const useCanChange = (project: Project) => useCan("prj.projects.manage") && project.status !== "Closed";

const AddButton = ({ children, onClick }: { children: ReactNode; onClick: () => void }) => (
  <Button variant="secondary" onClick={onClick}>
    {children}
  </Button>
);

const taskColumns: Column<ProjectTask>[] = [
  { accessorKey: "name", header: msg("prj.task"), meta: { primary: true } },
  { accessorKey: "code", header: msg("ledger.col.code") },
  {
    accessorKey: "hours",
    header: msg("prj.hours"),
    meta: { numeric: true },
    cell: ({ row: { original: t } }) => <Used used={t.hours} budget={t.budgetHours} format={formatNumber} />,
  },
  {
    accessorKey: "cost",
    header: msg("prj.cost"),
    meta: { numeric: true },
    cell: ({ row: { original: t } }) => <Used used={t.cost} budget={t.budgetCost} format={formatMoney} />,
  },
  {
    accessorKey: "closed",
    header: msg("ledger.col.status"),
    cell: ({ row }) =>
      row.original.closed ? (
        <Badge>{msg("prj.task.closed")}</Badge>
      ) : (
        <Badge tone="success">{msg("prj.task.open")}</Badge>
      ),
  },
];

export function Tasks({ project }: { project: Project }) {
  const canChange = useCanChange(project);
  const [editing, setEditing] = useState<ProjectTask | "new" | null>(null);
  return (
    <>
      <DataTable
        label={msg("prj.tasks")}
        columns={taskColumns}
        rows={project.tasks}
        rowId={(t) => t.code}
        onRowClick={canChange ? setEditing : undefined}
        searchable={project.tasks.length > 10}
        toolbar={canChange && <AddButton onClick={() => setEditing("new")}>{msg("prj.task.new")}</AddButton>}
        empty={<EmptyState title={msg("prj.tasks.empty")} />}
      />
      {editing && (
        <TaskDialog
          project={project}
          task={editing === "new" ? undefined : editing}
          onClose={() => setEditing(null)}
        />
      )}
    </>
  );
}

const rate = (key: "costRate" | "billRate", header: string): Column<ProjectMember> => ({
  accessorKey: key,
  header,
  meta: { numeric: true },
  cell: ({ row }) => formatMoney(row.original[key]),
});

export function Team({ project }: { project: Project }) {
  const canChange = useCanChange(project);
  const [editing, setEditing] = useState<ProjectMember | "new" | null>(null);
  const columns: Column<ProjectMember>[] = [
    { accessorKey: "userName", header: msg("prj.person"), meta: { primary: true } },
    { accessorKey: "role", header: msg("prj.role") },
    rate("costRate", msg("prj.costRate")),
    ...(project.billing === "TimeAndMaterials" ? [rate("billRate", msg("prj.billRate"))] : []),
  ];
  return (
    <>
      <DataTable
        label={msg("prj.team")}
        columns={columns}
        rows={project.members}
        rowId={(m) => m.userName}
        onRowClick={canChange ? setEditing : undefined}
        searchable={false}
        toolbar={
          canChange && <AddButton onClick={() => setEditing("new")}>{msg("prj.member.new")}</AddButton>
        }
        empty={<EmptyState title={msg("prj.team.empty")} />}
      />
      {editing && (
        <MemberDialog
          project={project}
          member={editing === "new" ? undefined : editing}
          onClose={() => setEditing(null)}
        />
      )}
    </>
  );
}

/** Milestones with buttons per row; also on the billing page. */
export function MilestoneTable({
  milestones,
  actions,
  toolbar,
}: {
  milestones: Milestone[];
  actions?: (milestone: Milestone) => ReactNode;
  toolbar?: ReactNode;
}) {
  const columns: Column<Milestone>[] = [
    { accessorKey: "name", header: msg("prj.milestone.one"), meta: { primary: true } },
    {
      accessorKey: "dueDate",
      header: msg("doc.due"),
      cell: ({ row: { original: m } }) => (
        <span className={m.status === "Pending" && m.dueDate < today() ? "text-danger" : undefined}>
          {formatDate(m.dueDate)}
        </span>
      ),
    },
    {
      accessorKey: "amount",
      header: msg("prj.amountBeforeTax"),
      meta: { numeric: true },
      cell: ({ row }) => formatMoney(row.original.amount),
    },
    {
      accessorKey: "status",
      header: msg("ledger.col.status"),
      cell: ({ row }) => <MilestoneBadge status={row.original.status} />,
    },
    { accessorKey: "invoiceNumber", header: msg("prj.invoice.one") },
    ...(actions
      ? [
          {
            id: "actions",
            header: msg("common.action"),
            enableSorting: false,
            cell: ({ row }) => <span className="flex justify-end gap-2">{actions(row.original)}</span>,
          } satisfies Column<Milestone>,
        ]
      : []),
  ];
  return (
    <DataTable
      label={msg("prj.milestones")}
      columns={columns}
      rows={milestones}
      rowId={(m) => m.id}
      searchable={false}
      toolbar={toolbar}
      empty={<EmptyState title={msg("prj.milestones.empty")} />}
    />
  );
}

export function Milestones({ project }: { project: Project }) {
  const canChange = useCanChange(project);
  const [editing, setEditing] = useState<Milestone | "new" | null>(null);
  const [reaching, setReaching] = useState<Milestone | null>(null);
  const planned = project.milestones.reduce((sum, m) => sum + m.amount, 0);
  return (
    <>
      <MilestoneTable
        milestones={project.milestones}
        toolbar={
          canChange &&
          planned < project.contractValue && (
            <AddButton onClick={() => setEditing("new")}>{msg("prj.milestone.new")}</AddButton>
          )
        }
        actions={
          canChange
            ? (m) =>
                m.status === "Pending" && (
                  <>
                    <Button size="sm" variant="ghost" onClick={() => setEditing(m)}>
                      {msg("common.edit")}
                    </Button>
                    <Button size="sm" variant="secondary" onClick={() => setReaching(m)}>
                      {msg("prj.milestone.reach")}
                    </Button>
                  </>
                )
            : undefined
        }
      />
      {editing && (
        <MilestoneDialog
          project={project}
          milestone={editing === "new" ? undefined : editing}
          onClose={() => setEditing(null)}
        />
      )}
      {reaching && (
        <ActionDialog
          open
          onClose={() => setReaching(null)}
          title={msg("prj.milestone.reachTitle", { name: reaching.name })}
          description={msg("prj.milestone.reachBody")}
          submitLabel={msg("prj.milestone.reach")}
          action={() => projectsApi.reachMilestone(project.code, reaching.id)}
          refresh={refresh}
          onDone={() => toast.success(msg("party.saved", { name: reaching.name }))}
        />
      )}
    </>
  );
}

export function ProjectTime({ project }: { project: Project }) {
  const time = useQuery({
    queryKey: ["prj", "time", project.code],
    queryFn: () => projectsApi.time({ project: project.code, from: project.startDate, to: today() }),
  });
  return (
    <QueryState query={time}>
      {(entries) => (
        <TimeTable
          entries={[...entries].reverse()}
          show={["person", "status", ...(project.billing === "TimeAndMaterials" ? ["value" as const] : [])]}
          empty={msg("prj.projectTime.empty")}
        />
      )}
    </QueryState>
  );
}

export function Costs({ project }: { project: Project }) {
  const canEnter = useCan("prj.costs.manage");
  const [adding, setAdding] = useState(false);
  const [removing, setRemoving] = useState<ProjectCost | null>(null);
  const costs = useQuery({
    queryKey: ["prj", "costs", project.code],
    queryFn: () => projectsApi.costs(project.code),
  });
  const columns: Column<ProjectCost>[] = [
    { accessorKey: "description", header: msg("prj.what"), meta: { primary: true } },
    {
      accessorKey: "date",
      header: msg("ledger.journal.date"),
      cell: ({ row }) => formatDate(row.original.date),
    },
    { id: "type", accessorFn: (c) => msg(`prj.cost.${c.type}`), header: msg("prj.costType") },
    {
      id: "task",
      accessorFn: (c) => project.tasks.find((t) => t.code === c.taskCode)?.name ?? c.taskCode,
      header: msg("prj.task"),
    },
    {
      accessorKey: "amount",
      header: msg("prj.cost"),
      meta: { numeric: true },
      cell: ({ row }) => formatMoney(row.original.amount),
    },
    ...(project.billing === "TimeAndMaterials"
      ? [
          {
            id: "bill",
            accessorFn: (c) => (c.billable ? c.billAmount : ""),
            header: msg("prj.toBill"),
            meta: { numeric: true },
            cell: ({ row: { original: c } }) => (c.billable ? formatMoney(c.billAmount) : ""),
          } satisfies Column<ProjectCost>,
          {
            accessorKey: "invoiceNumber",
            header: msg("prj.invoice.one"),
          } satisfies Column<ProjectCost>,
        ]
      : []),
    ...(canEnter && project.status !== "Closed"
      ? [
          {
            id: "actions",
            header: msg("common.action"),
            enableSorting: false,
            cell: ({ row: { original: c } }) =>
              c.source === "Manual" &&
              !c.invoiceNumber && (
                <Button size="sm" variant="ghost" onClick={() => setRemoving(c)}>
                  {msg("prj.time.remove")}
                </Button>
              ),
          } satisfies Column<ProjectCost>,
        ]
      : []),
  ];
  return (
    <QueryState query={costs}>
      {(rows) => (
        <>
          <DataTable
            label={msg("prj.costs")}
            columns={columns}
            rows={[...rows].reverse()}
            rowId={(c) => c.id}
            searchable={rows.length > 10}
            toolbar={
              canEnter &&
              project.status === "Active" &&
              project.tasks.some((t) => !t.closed) && (
                <AddButton onClick={() => setAdding(true)}>{msg("prj.cost.new")}</AddButton>
              )
            }
            empty={<EmptyState title={msg("prj.costs.empty")} />}
          />
          {adding && <CostDialog project={project} onClose={() => setAdding(false)} />}
          {removing && (
            <ActionDialog
              open
              danger
              onClose={() => setRemoving(null)}
              title={msg("prj.cost.removeTitle")}
              description={`${removing.description}: ${formatMoney(removing.amount)}`}
              submitLabel={msg("prj.time.remove")}
              action={() => projectsApi.removeCost(project.code, removing.id)}
              refresh={refresh}
              onDone={() => toast.success(msg("prj.cost.removed"))}
            />
          )}
        </>
      )}
    </QueryState>
  );
}

export function Invoices({ code }: { code: string }) {
  const invoices = useQuery({
    queryKey: ["prj", "invoices", code],
    queryFn: () => projectsApi.invoices(code),
  });
  return <QueryState query={invoices}>{(rows) => <ProjectInvoices invoices={rows} />}</QueryState>;
}
