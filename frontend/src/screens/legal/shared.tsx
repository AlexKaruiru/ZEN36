"use client";

import { type QueryKey, useQuery } from "@tanstack/react-query";
import { Badge, type Tone } from "@/components/ui";
import { type Contract, type LegalCase, legalApi, type Obligation } from "@/lib/api/legal/legal";
import { formatDate, formatMoney, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";

export const paths = {
  contracts: "/legal/contracts",
  cases: "/legal/cases",
  obligations: "/legal/obligations",
};
/** What is out of date after any change here. */
export const refresh: QueryKey[] = [["legal"]];

export const useChoices = () => useQuery({ queryKey: ["legal", "choices"], queryFn: legalApi.choices });
export const useContracts = () => useQuery({ queryKey: ["legal", "contracts"], queryFn: legalApi.contracts });
export const useCases = () => useQuery({ queryKey: ["legal", "cases"], queryFn: legalApi.cases });
export const useObligations = () =>
  useQuery({ queryKey: ["legal", "obligations"], queryFn: legalApi.obligations });

const contractTones: Record<Contract["state"], Tone> = {
  PendingApproval: "warning",
  Active: "success",
  Expired: "danger",
  Terminated: "neutral",
  Rejected: "danger",
};
export const ContractBadge = ({ state }: { state: Contract["state"] }) => (
  <Badge tone={contractTones[state]}>{msg(`legal.state.${state}`)}</Badge>
);

export const CaseBadge = ({ legalCase }: { legalCase: LegalCase }) => (
  <Badge tone={legalCase.closedOn ? "neutral" : "primary"}>
    {msg(legalCase.closedOn ? "legal.case.closed" : "legal.case.open")}
  </Badge>
);

export const isLate = (o: Obligation) => Boolean(o.nextDueDate && o.nextDueDate < today());
export const ObligationBadge = ({ obligation: o }: { obligation: Obligation }) => (
  <Badge tone={!o.nextDueDate ? "success" : isLate(o) ? "danger" : "primary"}>
    {msg(!o.nextDueDate ? "legal.obligation.done" : isLate(o) ? "legal.late" : "legal.obligation.open")}
  </Badge>
);

/** A day that asks for something: red once it is past. */
export const DueDate = ({ date, late = date < today() }: { date: string; late?: boolean }) => (
  <span className={late ? "font-medium text-danger" : undefined}>
    {formatDate(date)}
    {late && <span className="sr-only"> {msg("legal.late")}</span>}
  </span>
);

/** The next step of a case: of its latest event that names one, as in the reminders. */
export const nextStep = (c: LegalCase) =>
  c.closedOn
    ? undefined
    : c.events
        .filter((e) => e.nextActionOn)
        .reduce<LegalCase["events"][number] | undefined>(
          (last, e) => (last && last.eventDate > e.eventDate ? last : e),
          undefined,
        );

export const worth = (value: number | null | undefined, currency: string | null | undefined) =>
  value === null || value === undefined ? null : `${formatMoney(value)} ${currency ?? ""}`.trim();
