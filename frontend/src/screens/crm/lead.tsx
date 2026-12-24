"use client";

import { useQuery } from "@tanstack/react-query";
import { useEffect, useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { QueryState } from "@/components/query-state";
import { Button, Card, CardBody, Facts, PageHeader, Section, TextLink, toast } from "@/components/ui";
import { ScreenLink, useCan, useScreenTab, useWorkspace } from "@/components/workspace/workspace";
import { crmApi, type Lead } from "@/lib/api/crm/crm";
import { formatDateTime, formatMoney } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { RecordActivities } from "./activity-table";
import { ConvertDialog, DisqualifyDialog, LeadDialog } from "./lead-dialogs";
import { isOpenLead, LeadBadge, paths, refresh } from "./shared";

export default function LeadScreen() {
  const id = useScreenTab().params.id ?? "";
  const lead = useQuery({ queryKey: ["crm", "lead", id], queryFn: () => crmApi.lead(id) });
  return <QueryState query={lead}>{(l) => <LeadPage lead={l} />}</QueryState>;
}

function LeadPage({ lead }: { lead: Lead }) {
  const { setTitle } = useScreenTab();
  useEffect(() => setTitle(lead.fullName), [setTitle, lead.fullName]);
  const { open } = useWorkspace();
  const canChange = useCan("crm.leads.manage") && isOpenLead(lead);
  const [doing, setDoing] = useState<"edit" | "qualify" | "disqualify" | "convert" | null>(null);
  const close = () => setDoing(null);
  return (
    <>
      <PageHeader
        title={
          <span className="flex items-center gap-3">
            {lead.fullName}
            <LeadBadge status={lead.status} />
          </span>
        }
        description={lead.company}
        actions={
          canChange && (
            <>
              <Button variant="secondary" onClick={() => setDoing("edit")}>
                {msg("common.edit")}
              </Button>
              <Button variant="secondary" onClick={() => setDoing("disqualify")}>
                {msg("crm.disqualify")}
              </Button>
              {lead.status === "New" && (
                <Button variant="secondary" onClick={() => setDoing("qualify")}>
                  {msg("crm.qualify")}
                </Button>
              )}
              <Button onClick={() => setDoing("convert")}>{msg("crm.convert")}</Button>
            </>
          )
        }
      />
      <div className="space-y-6">
        <Card>
          <CardBody>
            <Facts
              items={[
                { label: msg("ledger.col.number"), value: lead.number },
                { label: msg("org.phone"), value: lead.phone },
                { label: msg("org.email"), value: lead.email },
                { label: msg("crm.source"), value: lead.source },
                {
                  label: msg("crm.lead.value"),
                  value: lead.estimatedValue != null && formatMoney(lead.estimatedValue),
                },
                { label: msg("crm.owner"), value: lead.owner },
                { label: msg("crm.received"), value: formatDateTime(lead.createdAt) },
                {
                  label: msg("crm.becameAccount"),
                  value: lead.accountId && (
                    <TextLink asChild>
                      <ScreenLink href={`${paths.accounts}/${lead.accountId}`}>
                        {msg("crm.openAccount")}
                      </ScreenLink>
                    </TextLink>
                  ),
                },
                {
                  label: msg("crm.becameDeal"),
                  value: lead.opportunityId && (
                    <TextLink asChild>
                      <ScreenLink href={`${paths.opportunities}/${lead.opportunityId}`}>
                        {msg("crm.openDeal")}
                      </ScreenLink>
                    </TextLink>
                  ),
                },
                { label: msg("crm.disqualifiedBecause"), value: lead.disqualifyReason, wide: true },
              ]}
            />
          </CardBody>
        </Card>
        <Section title={msg("menu.crm.activities")}>
          <RecordActivities about={{ leadId: lead.id }} />
        </Section>
      </div>
      {doing === "edit" && <LeadDialog lead={lead} onClose={close} />}
      {doing === "disqualify" && <DisqualifyDialog lead={lead} onClose={close} />}
      {doing === "convert" && (
        <ConvertDialog
          lead={lead}
          onClose={close}
          onDone={(l) => {
            toast.success(msg("crm.converted", { name: l.fullName }));
            open(
              l.opportunityId
                ? `${paths.opportunities}/${l.opportunityId}`
                : `${paths.accounts}/${l.accountId}`,
            );
          }}
        />
      )}
      {doing === "qualify" && (
        <ActionDialog
          open
          onClose={close}
          title={`${msg("crm.qualify")}: ${lead.fullName}`}
          description={msg("crm.qualifyBody")}
          submitLabel={msg("crm.qualify")}
          action={() => crmApi.qualify(lead.id)}
          refresh={refresh}
        />
      )}
    </>
  );
}
