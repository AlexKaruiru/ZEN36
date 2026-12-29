"use client";

import { type QueryKey, useQuery } from "@tanstack/react-query";
import { Badge, type Tone } from "@/components/ui";
import { type CalendarEntry, type ReturnKey, type TaxReturn, taxApi } from "@/lib/api/tax/tax";
import { msg } from "@/lib/i18n/msg";

export const paths = {
  obligations: "/tax/obligations",
  return: ({ code, year, month }: ReturnKey) => `/tax/returns/${code}/${year}/${month}`,
};
/** What is out of date after any change here. */
export const refresh: QueryKey[] = [["tax"]];

export const useObligations = () =>
  useQuery({ queryKey: ["tax", "obligations"], queryFn: taxApi.obligations });

/** "2026-11" as the backend writes a month -> the first of it. */
export const monthOf = (period: string) => `${period}-01`;
export const keyOf = (r: { obligationCode: string; period: string }): ReturnKey => ({
  code: r.obligationCode,
  year: Number(r.period.slice(0, 4)),
  month: Number(r.period.slice(5, 7)),
});

type Status = CalendarEntry["status"] | TaxReturn["status"];
const tones: Record<Status, Tone> = {
  Upcoming: "neutral",
  Draft: "neutral",
  Due: "warning",
  Overdue: "danger",
  Filed: "primary",
  Paid: "success",
};
export const filingTone = (status: Status) => tones[status];
export const FilingBadge = ({ status }: { status: Status }) => (
  <Badge tone={tones[status]}>{msg(`filing.status.${status}`)}</Badge>
);
