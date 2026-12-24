"use client";

import { Plus } from "lucide-react";
import { useState } from "react";
import { QueryState } from "@/components/query-state";
import { Button, PageHeader } from "@/components/ui";
import { ViewSelect } from "@/components/view-select";
import { useCan, useWorkspace } from "@/components/workspace/workspace";
import type { Opportunity } from "@/lib/api/crm/crm";
import { msg } from "@/lib/i18n/msg";
import { same } from "@/lib/text";
import { OpportunityDialog } from "./opportunity-dialogs";
import { isLate, OpportunityTable } from "./opportunity-table";
import { isOpenDeal, paths, useOpportunities } from "./shared";

const views = {
  open: isOpenDeal,
  mine: (o: Opportunity, me: string) => isOpenDeal(o) && same(o.owner, me),
  late: isLate,
  won: (o: Opportunity) => o.stage === "Won",
  lost: (o: Opportunity) => o.stage === "Lost",
  all: () => true,
};
type View = keyof typeof views;

export default function OpportunitiesScreen() {
  const { open, userName } = useWorkspace();
  const canManage = useCan("crm.opportunities.manage");
  const seesAll = useCan("crm.opportunities.view_all");
  const opportunities = useOpportunities();
  const [view, setView] = useState<View>("open");
  const [adding, setAdding] = useState(false);
  return (
    <>
      <PageHeader
        title={msg("menu.crm.opportunities")}
        description={msg(seesAll ? "crm.opportunities.intro" : "crm.opportunities.introOwn")}
        actions={
          canManage && (
            <Button onClick={() => setAdding(true)}>
              <Plus aria-hidden />
              {msg("crm.opportunity.new")}
            </Button>
          )
        }
      />
      <QueryState query={opportunities}>
        {(all) => (
          <OpportunityTable
            rows={all.filter((o) => views[view](o, userName))}
            toolbar={
              <ViewSelect
                views={Object.keys(views) as View[]}
                text={(v) => msg(`crm.opportunities.view.${v}`)}
                value={view}
                onChange={setView}
              />
            }
            empty={msg(all.length ? "records.noneInView" : "crm.opportunities.empty")}
          />
        )}
      </QueryState>
      {adding && (
        <OpportunityDialog
          onClose={() => setAdding(false)}
          onSaved={(o) => open(`${paths.opportunities}/${o.id}`)}
        />
      )}
    </>
  );
}
