"use client";

import { useQuery } from "@tanstack/react-query";
import { Plus } from "lucide-react";
import { useState } from "react";
import { QueryState } from "@/components/query-state";
import { Button, PageHeader } from "@/components/ui";
import { ViewSelect } from "@/components/view-select";
import { useCan, useWorkspace } from "@/components/workspace/workspace";
import { type Activity, crmApi } from "@/lib/api/crm/crm";
import { msg } from "@/lib/i18n/msg";
import { same } from "@/lib/text";
import { ActivityDialog } from "./activity-dialogs";
import { ActivityTable } from "./activity-table";

const views = {
  mine: (a: Activity, me: string) => !a.doneOn && same(a.assignedTo, me),
  open: (a: Activity) => !a.doneOn,
  late: (a: Activity) => a.overdue,
  done: (a: Activity) => Boolean(a.doneOn),
  all: () => true,
};
type View = keyof typeof views;

export default function ActivitiesScreen() {
  const { userName } = useWorkspace();
  const canManage = useCan("crm.activities.manage");
  const [view, setView] = useState<View>(canManage ? "mine" : "open");
  const [adding, setAdding] = useState(false);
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
        {(all) => (
          <ActivityTable
            rows={all.filter((a) => views[view](a, userName))}
            toolbar={
              <ViewSelect
                views={Object.keys(views) as View[]}
                text={(v) => msg(`crm.activities.view.${v}`)}
                value={view}
                onChange={setView}
              />
            }
            empty={msg(all.length ? "records.noneInView" : "crm.activities.empty")}
          />
        )}
      </QueryState>
      {adding && <ActivityDialog onClose={() => setAdding(false)} />}
    </>
  );
}
