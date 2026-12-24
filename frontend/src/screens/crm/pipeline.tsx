"use client";

import { useQuery } from "@tanstack/react-query";
import { MoreHorizontal } from "lucide-react";
import { useState } from "react";
import { QueryState } from "@/components/query-state";
import { Button, Checkbox, EmptyState, Menu, MenuItem, PageHeader, TextLink } from "@/components/ui";
import { ScreenLink, useCan, useWorkspace } from "@/components/workspace/workspace";
import { crmApi, type Opportunity, type PipelineRow, type Stage } from "@/lib/api/crm/crm";
import { formatMoney } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { same } from "@/lib/text";
import { EndDialog, MoveDialog } from "./opportunity-dialogs";
import { CloseDate } from "./opportunity-table";
import { isOpenDeal, openStages, paths, stageText, useOpportunities } from "./shared";

type Doing = { deal: Opportunity; to: Stage };

/** The open opportunities side by side, by stage; the totals come from the backend, per currency. */
export default function PipelineScreen() {
  const { userName } = useWorkspace();
  const seesAll = useCan("crm.opportunities.view_all");
  const canMove = useCan("crm.opportunities.manage");
  const opportunities = useOpportunities();
  const totals = useQuery({ queryKey: ["crm", "pipeline"], queryFn: crmApi.pipeline });
  const [mine, setMine] = useState(false);
  const [doing, setDoing] = useState<Doing | null>(null);
  const close = () => setDoing(null);
  return (
    <>
      <PageHeader
        title={msg("menu.crm.pipeline")}
        description={msg(seesAll ? "crm.pipeline.intro" : "crm.pipeline.introOwn")}
        actions={
          seesAll && (
            <Checkbox
              checked={mine}
              onCheckedChange={(on) => setMine(on === true)}
              label={msg("crm.pipeline.mine")}
            />
          )
        }
      />
      <QueryState query={opportunities}>
        {(all) => {
          const open = all.filter(isOpenDeal);
          if (open.length === 0) return <EmptyState title={msg("crm.pipeline.empty")} />;
          const shown = open.filter((o) => !mine || same(o.owner, userName));
          return (
            <div className="grid gap-4 md:grid-cols-2 xl:grid-cols-4">
              {openStages.map((stage) => (
                <StageColumn
                  key={stage}
                  stage={stage}
                  deals={shown.filter((o) => o.stage === stage)}
                  // The totals are of everything the user sees, so they go when only some of it shows.
                  totals={mine ? [] : (totals.data ?? []).filter((t) => t.stage === stage)}
                  onMove={canMove ? (deal, to) => setDoing({ deal, to }) : undefined}
                />
              ))}
            </div>
          );
        }}
      </QueryState>
      {doing &&
        (doing.to === "Won" || doing.to === "Lost" ? (
          <EndDialog opportunity={doing.deal} won={doing.to === "Won"} onClose={close} />
        ) : (
          <MoveDialog opportunity={doing.deal} to={doing.to} onClose={close} />
        ))}
    </>
  );
}

function StageColumn({
  stage,
  deals,
  totals,
  onMove,
}: {
  stage: Stage;
  deals: Opportunity[];
  totals: PipelineRow[];
  onMove?: (deal: Opportunity, to: Stage) => void;
}) {
  const targets: Stage[] = [...openStages.filter((s) => s !== stage), "Won", "Lost"];
  return (
    <section aria-label={stageText(stage)} className="min-w-0 rounded-lg bg-subtle p-3">
      <h2 className="flex items-center justify-between gap-2 font-semibold">
        {stageText(stage)}
        <span className="font-normal text-muted text-sm">{deals.length}</span>
      </h2>
      {totals.map((t) => (
        <p key={t.currencyCode} className="mt-1 text-muted text-sm tabular-nums">
          <span className="font-medium text-ink">
            {formatMoney(t.amount)} {t.currencyCode}
          </span>
          <br />
          {msg("crm.pipeline.weighted", { amount: formatMoney(t.weightedAmount) })}
        </p>
      ))}
      <ul className="mt-3 space-y-2">
        {deals.map((deal) => (
          <li key={deal.id} className="rounded-md border border-line bg-surface p-3 text-sm">
            <div className="flex items-start justify-between gap-2">
              <div className="min-w-0">
                <TextLink asChild>
                  <ScreenLink href={`${paths.opportunities}/${deal.id}`}>{deal.title}</ScreenLink>
                </TextLink>
                <p className="truncate text-muted">{deal.accountName}</p>
              </div>
              {onMove && (
                <Menu
                  trigger={
                    <Button
                      variant="ghost"
                      size="icon"
                      aria-label={msg("crm.moveOf", { name: deal.title })}
                      className="-mt-1 -mr-1 shrink-0"
                    >
                      <MoreHorizontal aria-hidden />
                    </Button>
                  }
                >
                  {targets.map((to) => (
                    <MenuItem key={to} danger={to === "Lost"} onSelect={() => onMove(deal, to)}>
                      {msg("crm.moveTo", { stage: stageText(to) })}
                    </MenuItem>
                  ))}
                </Menu>
              )}
            </div>
            <p className="mt-2 font-medium tabular-nums">
              {formatMoney(deal.amount)} {deal.currencyCode}
              <span className="ml-2 font-normal text-muted">{deal.probability}%</span>
            </p>
            <div className="mt-1 flex flex-wrap justify-between gap-x-3 text-muted">
              <CloseDate opportunity={deal} />
              <span>{deal.owner}</span>
            </div>
          </li>
        ))}
      </ul>
    </section>
  );
}
