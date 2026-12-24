"use client";

import { useQuery } from "@tanstack/react-query";
import { type ReactNode, useState } from "react";
import { QueryState } from "@/components/query-state";
import { Badge, Button, type Column, DataTable, EmptyState, TextLink } from "@/components/ui";
import { ScreenLink, useCan } from "@/components/workspace/workspace";
import { type About, type Activity, crmApi } from "@/lib/api/crm/crm";
import { formatDate } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { ActivityDialog, DoneDialog, kindText } from "./activity-dialogs";
import { aboutPath } from "./shared";

/** What is to do and what was done, with "Done" and "Edit" on what is still open. */
export function ActivityTable({
  rows,
  ofOneRecord = false,
  toolbar,
  empty = msg("crm.activities.empty"),
}: {
  rows: Activity[];
  ofOneRecord?: boolean;
  toolbar?: ReactNode;
  empty?: string;
}) {
  const canManage = useCan("crm.activities.manage");
  const [doing, setDoing] = useState<{ what: "edit" | "done"; activity: Activity } | null>(null);
  const close = () => setDoing(null);
  const columns: Column<Activity>[] = [
    {
      accessorKey: "subject",
      header: msg("crm.subject"),
      meta: { primary: true },
      cell: ({ row: { original: a } }) => (
        <div className="min-w-0">
          <span className="font-medium">{a.subject}</span>
          {(a.outcome ?? a.notes) && <p className="text-muted text-sm">{a.outcome ?? a.notes}</p>}
        </div>
      ),
    },
    { id: "kind", accessorFn: (a) => kindText(a.kind), header: msg("crm.kind") },
    ...(ofOneRecord
      ? []
      : [
          {
            accessorKey: "about",
            header: msg("crm.about"),
            cell: ({ row: { original: a } }) => (
              <TextLink asChild>
                <ScreenLink href={aboutPath(a)}>{a.about}</ScreenLink>
              </TextLink>
            ),
          } satisfies Column<Activity>,
        ]),
    { accessorKey: "assignedTo", header: msg("crm.assignedTo") },
    {
      accessorKey: "dueOn",
      header: msg("crm.dueOn"),
      enableGlobalFilter: false,
      cell: ({ row: { original: a } }) =>
        a.dueOn && (
          <span className="inline-flex items-center gap-2">
            {formatDate(a.dueOn)}
            {a.overdue && <Badge tone="danger">{msg("crm.late")}</Badge>}
          </span>
        ),
    },
    {
      accessorKey: "doneOn",
      header: msg("crm.doneOn"),
      enableGlobalFilter: false,
      cell: ({ row }) => row.original.doneOn && formatDate(row.original.doneOn),
    },
    ...(canManage && rows.some((a) => !a.doneOn)
      ? [
          {
            id: "actions",
            header: msg("common.action"),
            enableSorting: false,
            cell: ({ row: { original: activity } }) =>
              !activity.doneOn && (
                <span className="flex gap-2">
                  <Button size="sm" variant="secondary" onClick={() => setDoing({ what: "done", activity })}>
                    {msg("crm.done")}
                  </Button>
                  <Button size="sm" variant="ghost" onClick={() => setDoing({ what: "edit", activity })}>
                    {msg("common.edit")}
                  </Button>
                </span>
              ),
          } satisfies Column<Activity>,
        ]
      : []),
  ];
  return (
    <>
      <DataTable
        label={msg("menu.crm.activities")}
        columns={columns}
        rows={rows}
        rowId={(a) => a.id}
        searchable={!ofOneRecord || rows.length > 10}
        toolbar={toolbar}
        empty={<EmptyState title={empty} />}
      />
      {doing?.what === "edit" && <ActivityDialog activity={doing.activity} onClose={close} />}
      {doing?.what === "done" && <DoneDialog activity={doing.activity} onClose={close} />}
    </>
  );
}

/** The activities of one lead, account or opportunity. */
export function RecordActivities({ about }: { about: About }) {
  const canManage = useCan("crm.activities.manage");
  const [adding, setAdding] = useState(false);
  const activities = useQuery({
    queryKey: ["crm", "activities", about],
    queryFn: () => crmApi.activities(about),
  });
  return (
    <>
      <QueryState query={activities}>
        {(rows) => (
          <ActivityTable
            rows={rows}
            ofOneRecord
            toolbar={
              canManage && (
                <Button variant="secondary" onClick={() => setAdding(true)}>
                  {msg("crm.activity.new")}
                </Button>
              )
            }
          />
        )}
      </QueryState>
      {adding && <ActivityDialog about={about} onClose={() => setAdding(false)} />}
    </>
  );
}
