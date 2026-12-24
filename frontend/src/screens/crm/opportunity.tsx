"use client";

import { useQuery } from "@tanstack/react-query";
import { useEffect, useState } from "react";
import { QueryState } from "@/components/query-state";
import { Button, Card, CardBody, type Column, DataTable, Facts, PageHeader, Section } from "@/components/ui";
import { useCan, useScreenTab } from "@/components/workspace/workspace";
import { crmApi, type Opportunity } from "@/lib/api/crm/crm";
import { formatDate, formatMoney } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { RecordActivities } from "./activity-table";
import { EndDialog, MoveDialog, OpportunityDialog } from "./opportunity-dialogs";
import { CloseDate } from "./opportunity-table";
import { AccountLink, isOpenDeal, StageBadge, stageText } from "./shared";

type Change = Opportunity["history"][number];

const history: Column<Change>[] = [
  {
    accessorKey: "changedOn",
    header: msg("ledger.journal.date"),
    meta: { primary: true },
    cell: ({ row }) => formatDate(row.original.changedOn),
  },
  { id: "from", accessorFn: (c) => stageText(c.fromStage), header: msg("common.from") },
  { id: "to", accessorFn: (c) => stageText(c.toStage), header: msg("common.to") },
  { accessorKey: "note", header: msg("ledger.col.memo") },
  { accessorKey: "createdBy", header: msg("crm.by") },
];

export default function OpportunityScreen() {
  const id = useScreenTab().params.id ?? "";
  const opportunity = useQuery({
    queryKey: ["crm", "opportunity", id],
    queryFn: () => crmApi.opportunity(id),
  });
  return <QueryState query={opportunity}>{(o) => <OpportunityPage opportunity={o} />}</QueryState>;
}

function OpportunityPage({ opportunity: o }: { opportunity: Opportunity }) {
  const { setTitle } = useScreenTab();
  useEffect(() => setTitle(o.title), [setTitle, o.title]);
  const canChange = useCan("crm.opportunities.manage") && isOpenDeal(o);
  const [doing, setDoing] = useState<"edit" | "move" | "win" | "lose" | null>(null);
  const close = () => setDoing(null);
  return (
    <>
      <PageHeader
        title={
          <span className="flex items-center gap-3">
            {o.title}
            <StageBadge stage={o.stage} />
          </span>
        }
        description={o.number}
        actions={
          canChange && (
            <>
              <Button variant="secondary" onClick={() => setDoing("edit")}>
                {msg("common.edit")}
              </Button>
              <Button variant="secondary" onClick={() => setDoing("move")}>
                {msg("crm.move")}
              </Button>
              <Button variant="secondary" onClick={() => setDoing("lose")}>
                {msg("crm.lose")}
              </Button>
              <Button onClick={() => setDoing("win")}>{msg("crm.win")}</Button>
            </>
          )
        }
      />
      <div className="space-y-6">
        <Card>
          <CardBody>
            <Facts
              items={[
                {
                  label: msg("crm.account.one"),
                  value: <AccountLink id={o.accountId} name={o.accountName} />,
                },
                { label: msg("crm.amount"), value: `${formatMoney(o.amount)} ${o.currencyCode}` },
                { label: msg("crm.chance"), value: isOpenDeal(o) && `${o.probability}%` },
                {
                  label: msg("crm.weighted"),
                  value: isOpenDeal(o) && `${formatMoney(o.weightedAmount)} ${o.currencyCode}`,
                },
                {
                  label: msg(o.closedOn ? "crm.closedOn" : "crm.expectedClose"),
                  value: (o.closedOn ?? o.expectedClose) && <CloseDate opportunity={o} />,
                },
                { label: msg("crm.owner"), value: o.owner },
                { label: msg("crm.lostBecause"), value: o.lostReason, wide: true },
              ]}
            />
          </CardBody>
        </Card>
        <Section title={msg("menu.crm.activities")}>
          <RecordActivities about={{ opportunityId: o.id }} />
        </Section>
        {o.history.length > 0 && (
          <Section title={msg("crm.history")}>
            <DataTable
              label={msg("crm.history")}
              columns={history}
              rows={o.history}
              rowId={(c) => `${c.fromStage}-${c.toStage}-${o.history.indexOf(c)}`}
              searchable={false}
            />
          </Section>
        )}
      </div>
      {doing === "edit" && <OpportunityDialog opportunity={o} onClose={close} />}
      {doing === "move" && <MoveDialog opportunity={o} onClose={close} />}
      {(doing === "win" || doing === "lose") && (
        <EndDialog opportunity={o} won={doing === "win"} onClose={close} />
      )}
    </>
  );
}
