"use client";

import { useQuery } from "@tanstack/react-query";
import { Plus } from "lucide-react";
import { useState } from "react";
import { QueryState } from "@/components/query-state";
import {
  Button,
  Calendar,
  type CalendarItem,
  type Layout,
  LayoutSwitch,
  PageHeader,
  useCalendar,
} from "@/components/ui";
import { ViewSelect } from "@/components/view-select";
import { useCan, useWorkspace } from "@/components/workspace/workspace";
import { type Activity, crmApi } from "@/lib/api/crm/crm";
import { msg } from "@/lib/i18n/msg";
import { same } from "@/lib/text";
import { ActivityDialog, kindText } from "./activity-dialogs";
import { ActivityTable } from "./activity-table";
import { aboutPath } from "./shared";

const views = {
  mine: (a: Activity, me: string) => !a.doneOn && same(a.assignedTo, me),
  open: (a: Activity) => !a.doneOn,
  late: (a: Activity) => a.overdue,
  done: (a: Activity) => Boolean(a.doneOn),
  all: () => true,
};
type View = keyof typeof views;

/** On the day it is due, or was done; without either it has no place in a calendar. */
const activityItems = (rows: Activity[], open: (a: Activity) => void): CalendarItem[] =>
  rows.flatMap((a) => {
    const from = a.doneOn ?? a.dueOn;
    if (!from) return [];
    return {
      id: a.id,
      title: a.subject,
      detail: [kindText(a.kind), a.about, a.assignedTo].filter(Boolean).join(" · "),
      from,
      tone: a.doneOn ? "success" : a.overdue ? "danger" : "primary",
      onOpen: () => open(a),
    } as const;
  });

export default function ActivitiesScreen() {
  const { userName, open } = useWorkspace();
  const canManage = useCan("crm.activities.manage");
  const [view, setView] = useState<View>(canManage ? "mine" : "open");
  const [adding, setAdding] = useState(false);
  const [layout, setLayout] = useState<Layout>("list");
  const calendar = useCalendar();
  const activities = useQuery({
    queryKey: ["crm", "activities"],
    queryFn: () => crmApi.activities(),
  });
  return (
    <>
      <PageHeader
        title={msg("menu.crm.activities")}
        description={msg("crm.activities.intro")}
        actions={
          canManage && (
            <Button onClick={() => setAdding(true)}>
              <Plus aria-hidden />
              {msg("crm.activity.new")}
            </Button>
          )
        }
      />
      <QueryState query={activities}>
        {(all) => {
          const rows = all.filter((a) => views[view](a, userName));
          const toolbar = (
            <>
              <ViewSelect
                views={Object.keys(views) as View[]}
                text={(v) => msg(`crm.activities.view.${v}`)}
                value={view}
                onChange={setView}
              />
              <LayoutSwitch value={layout} onChange={setLayout} />
            </>
          );
          return layout === "calendar" ? (
            <Calendar
              label={msg("menu.crm.activities")}
              items={activityItems(rows, (a) => open(aboutPath(a)))}
              toolbar={toolbar}
              {...calendar.props}
            />
          ) : (
            <ActivityTable
              rows={rows}
              toolbar={toolbar}
              empty={msg(all.length ? "records.noneInView" : "crm.activities.empty")}
            />
          );
        }}
      </QueryState>
      {adding && <ActivityDialog onClose={() => setAdding(false)} />}
    </>
  );
}
