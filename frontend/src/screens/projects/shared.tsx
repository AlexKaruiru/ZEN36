"use client";

import { type QueryKey, useQuery } from "@tanstack/react-query";
import { Badge, Combobox, Input, type Tone } from "@/components/ui";
import {
  type BillingMethod,
  type Choice,
  type Milestone,
  type ProjectStatus,
  projectsApi,
  type TimeEntry,
} from "@/lib/api/projects/projects";
import { cn } from "@/lib/cn";
import { msg } from "@/lib/i18n/msg";

export const paths = { projects: "/projects", billing: "/projects/billing" };
/** What is out of date after any change here; billing also makes an invoice in the ledger. */
export const refresh: QueryKey[] = [["prj"]];

/** Under "ledger", so a new customer or account shows up here at once. */
export const useChoices = () =>
  useQuery({ queryKey: ["ledger", "project-choices"], queryFn: projectsApi.choices });

const statusTones: Record<ProjectStatus, Tone> = {
  Active: "success",
  OnHold: "warning",
  Completed: "primary",
  Closed: "neutral",
};
export const ProjectBadge = ({ status }: { status: ProjectStatus }) => (
  <Badge tone={statusTones[status]}>{msg(`prj.status.${status}`)}</Badge>
);

const timeTones: Record<TimeEntry["status"], Tone> = {
  Draft: "neutral",
  Submitted: "warning",
  Approved: "success",
  Rejected: "danger",
};
export const TimeBadge = ({ status }: { status: TimeEntry["status"] }) => (
  <Badge tone={timeTones[status]}>{msg(`prj.time.${status}`)}</Badge>
);

const milestoneTones: Record<Milestone["status"], Tone> = {
  Pending: "neutral",
  Reached: "warning",
  Invoiced: "success",
};
export const MilestoneBadge = ({ status }: { status: Milestone["status"] }) => (
  <Badge tone={milestoneTones[status]}>{msg(`prj.milestone.${status}`)}</Badge>
);

export const billingText = (billing: BillingMethod) => msg(`prj.billing.${billing}`);

/** "14.5 of 40", red once it is more than planned; without a plan just what was used. */
export function Used({
  used,
  budget,
  format,
}: {
  used: number;
  budget: number;
  format: (value: number) => string;
}) {
  if (budget === 0) return format(used);
  return (
    <span className={cn(used > budget && "font-medium text-danger")}>
      {msg(used > budget ? "prj.usedOver" : "prj.used", { used: format(used), budget: format(budget) })}
    </span>
  );
}

/** One of the names the backend offers. */
export function ChoiceSelect({
  options,
  placeholder,
  codeFirst,
  ...props
}: {
  /** Undefined while loading. */
  options: Choice[] | undefined;
  placeholder: string;
  /** Accounts are known by their number: "4700 Project income". */
  codeFirst?: boolean;
  value: string;
  onChange: (code: string) => void;
  disabled?: boolean;
}) {
  return (
    <Combobox
      options={(options ?? []).map((o) =>
        codeFirst
          ? { value: o.code, label: `${o.code} ${o.name}` }
          : { value: o.code, label: o.name, hint: o.code },
      )}
      placeholder={options ? placeholder : msg("common.loading")}
      {...props}
    />
  );
}

/** A user of the system. Typed when they sign in elsewhere (an outside provider) and we have no list. */
export function PersonSelect({
  people,
  value,
  onChange,
}: {
  people: Choice[] | undefined;
  value: string;
  onChange: (userName: string) => void;
}) {
  if (people?.length === 0) {
    return <Input value={value} maxLength={100} onChange={(e) => onChange(e.target.value)} />;
  }
  // Someone who has left stays visible until somebody else is chosen.
  const known = !value || people?.some((p) => p.code === value);
  return (
    <ChoiceSelect
      options={known ? people : people && [...people, { code: value, name: value }]}
      placeholder={msg("prj.pickPerson")}
      value={value}
      onChange={onChange}
    />
  );
}
