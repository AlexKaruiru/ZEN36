"use client";

import { type QueryKey, useQuery } from "@tanstack/react-query";
import { Badge, Combobox, Select, TextLink, type Tone } from "@/components/ui";
import { ScreenLink } from "@/components/workspace/workspace";
import {
  type Activity,
  crmApi,
  type Lead,
  type Opportunity,
  type Stage,
  type Ticket,
} from "@/lib/api/crm/crm";
import { msg } from "@/lib/i18n/msg";

export const paths = {
  accounts: "/crm/accounts",
  leads: "/crm/leads",
  opportunities: "/crm/opportunities",
  activities: "/crm/activities",
  tickets: "/crm/tickets",
};
/** What is out of date after any change here. */
export const refresh: QueryKey[] = [["crm"]];

export const useChoices = () => useQuery({ queryKey: ["crm", "choices"], queryFn: crmApi.choices });
export const useAccounts = () => useQuery({ queryKey: ["crm", "accounts"], queryFn: crmApi.accounts });
export const useLeads = () => useQuery({ queryKey: ["crm", "leads"], queryFn: crmApi.leads });
export const useOpportunities = () =>
  useQuery({ queryKey: ["crm", "opportunities"], queryFn: () => crmApi.opportunities() });

/** Empty text is "not given". */
export const orNull = (text: string) => text.trim() || null;

/** Is this user name the person signed in? */
export const same = (a: string | null | undefined, b: string) => a?.toLowerCase() === b.toLowerCase();

export const isOpenLead = (lead: Lead) => lead.status === "New" || lead.status === "Qualified";
export const isOpenDeal = (o: Opportunity) => o.stage !== "Won" && o.stage !== "Lost";
export const isOpenTicket = (t: Ticket) => t.status === "Open" || t.status === "InProgress";

const leadTones: Record<Lead["status"], Tone> = {
  New: "primary",
  Qualified: "warning",
  Converted: "success",
  Disqualified: "neutral",
};
export const LeadBadge = ({ status }: { status: Lead["status"] }) => (
  <Badge tone={leadTones[status]}>{msg(`crm.lead.${status}`)}</Badge>
);

export const openStages: Stage[] = ["Prospecting", "Qualification", "Proposal", "Negotiation"];
export const stageText = (stage: Stage) => msg(`crm.stage.${stage}`);
export const StageBadge = ({ stage }: { stage: Stage }) => (
  <Badge tone={stage === "Won" ? "success" : stage === "Lost" ? "neutral" : "primary"}>
    {stageText(stage)}
  </Badge>
);

const ticketTones: Record<Ticket["status"], Tone> = {
  Open: "primary",
  InProgress: "warning",
  Resolved: "success",
  Closed: "neutral",
};
export const TicketBadge = ({ ticket }: { ticket: Ticket }) =>
  isOpenTicket(ticket) && ticket.overdue ? (
    <Badge tone="danger">{msg("crm.ticket.late")}</Badge>
  ) : (
    <Badge tone={ticketTones[ticket.status]}>{msg(`crm.ticket.${ticket.status}`)}</Badge>
  );

const priorityTones: Record<Ticket["priority"], Tone> = {
  Low: "neutral",
  Normal: "neutral",
  High: "warning",
  Urgent: "danger",
};
export const PriorityBadge = ({ priority }: { priority: Ticket["priority"] }) => (
  <Badge tone={priorityTones[priority]}>{msg(`crm.priority.${priority}`)}</Badge>
);

/** The page of the record an activity is about. */
export const aboutPath = (a: Pick<Activity, "leadId" | "accountId" | "opportunityId">) =>
  a.leadId
    ? `${paths.leads}/${a.leadId}`
    : a.opportunityId
      ? `${paths.opportunities}/${a.opportunityId}`
      : `${paths.accounts}/${a.accountId}`;

export const AccountLink = ({ id, name }: { id: string; name: string }) => (
  <TextLink asChild>
    <ScreenLink href={`${paths.accounts}/${id}`}>{name}</ScreenLink>
  </TextLink>
);

/** `value` is the account's id. */
export function CrmAccountSelect({
  placeholder = msg("crm.account.pick"),
  ...props
}: {
  placeholder?: string;
  value: string;
  onChange: (id: string) => void;
}) {
  const { data } = useAccounts();
  return (
    <Combobox
      options={(data ?? []).map((a) => ({ value: a.id, label: a.name, hint: a.industry ?? undefined }))}
      placeholder={data ? placeholder : msg("common.loading")}
      {...props}
    />
  );
}

/** Which part of a list to show. */
export function ViewSelect<V extends string>({
  views,
  text,
  value,
  onChange,
}: {
  views: V[];
  text: (view: V) => string;
  value: V;
  onChange: (view: V) => void;
}) {
  return (
    <Select aria-label={msg("common.show")} value={value} onChange={(e) => onChange(e.target.value as V)}>
      {views.map((v) => (
        <option key={v} value={v}>
          {text(v)}
        </option>
      ))}
    </Select>
  );
}
