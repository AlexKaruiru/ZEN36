"use client";

import { useQuery } from "@tanstack/react-query";
import { ChevronRight, ClipboardCheck } from "lucide-react";
import { Card, CardHeader } from "@/components/ui";
import { ScreenLink } from "@/components/workspace/workspace";
import { approvalsApi, type WaitingApproval } from "@/lib/api/settings/approvals";
import { formatDate, formatMoney } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";

type MessageId = Parameters<typeof msg>[0];

/** Loaded again each time it comes on show: the decisions are made on other screens. */
export const useApprovals = (mine = false) =>
  useQuery({
    queryKey: ["iam", "approvals", mine],
    queryFn: () => approvalsApi.waiting(mine),
    staleTime: 0,
  });

/** "Invoice INV-7" */
export const waitingTitle = ({ recordType, number }: WaitingApproval) =>
  `${msg(`notification.record.${recordType}` as MessageId)} ${number}`;

export const waitingAmount = ({ amount, currencyCode }: WaitingApproval) =>
  amount === null ? "" : [currencyCode, formatMoney(amount)].filter(Boolean).join(" ");

const shown = 5;

/** What waits longest for the user's approval; nothing at all when nothing waits. */
export function ApprovalsCard() {
  const { data: rows = [] } = useApprovals();
  if (rows.length === 0) return null;
  return (
    <Card className="mb-4 overflow-hidden">
      <CardHeader
        title={
          <span className="flex items-center gap-2.5">
            <ClipboardCheck className="size-4 text-primary" aria-hidden />
            {msg("approvals.count", { count: rows.length })}
          </span>
        }
      />
      <ul className="divide-y divide-line">
        {rows.slice(0, shown).map((w) => (
          <li key={`${w.recordType} ${w.number} ${w.maker}`}>
            <ScreenLink
              href={w.path}
              className="flex items-center gap-3 px-4 py-3 text-sm hover:bg-subtle focus-visible:-outline-offset-2 sm:px-5"
            >
              <span className="min-w-0 flex-1">
                <span className="block break-words font-medium">{waitingTitle(w)}</span>
                <span className="block break-words text-muted text-xs">
                  {[
                    w.about,
                    w.maker && msg("notification.from", { name: w.maker }),
                    msg("approvals.sinceDay", { date: formatDate(w.since.slice(0, 10)) }),
                  ]
                    .filter(Boolean)
                    .join(" · ")}
                </span>
              </span>
              <span className="shrink-0 tabular-nums">{waitingAmount(w)}</span>
              <ChevronRight className="size-4 shrink-0 text-muted" aria-hidden />
            </ScreenLink>
          </li>
        ))}
        {rows.length > shown && (
          <li>
            <ScreenLink
              href="/approvals"
              className="block px-4 py-3 font-medium text-primary text-sm hover:bg-subtle focus-visible:-outline-offset-2 sm:px-5"
            >
              {msg("approvals.all")}
            </ScreenLink>
          </li>
        )}
      </ul>
    </Card>
  );
}
