"use client";

import { useState } from "react";
import { useApprovals, waitingAmount, waitingTitle } from "@/components/approvals";
import { QueryState } from "@/components/query-state";
import { type Column, DataTable, EmptyState, PageHeader, Segmented } from "@/components/ui";
import { ScreenLink } from "@/components/workspace/workspace";
import type { WaitingApproval } from "@/lib/api/settings/approvals";
import { formatDateTime } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";

const columns: Column<WaitingApproval>[] = [
  {
    id: "record",
    accessorFn: waitingTitle,
    header: msg("approvals.record"),
    meta: { primary: true },
    cell: ({ row: { original: w } }) => (
      <ScreenLink href={w.path} className="break-words text-primary hover:underline">
        {waitingTitle(w)}
      </ScreenLink>
    ),
  },
  { accessorKey: "about", header: msg("notifications.about"), cell: ({ row }) => row.original.about ?? "" },
  {
    accessorKey: "amount",
    header: msg("approvals.amount"),
    meta: { numeric: true },
    cell: ({ row }) => <span className="whitespace-nowrap">{waitingAmount(row.original)}</span>,
  },
  { accessorKey: "maker", header: msg("approvals.maker") },
  {
    accessorKey: "since",
    header: msg("approvals.since"),
    enableGlobalFilter: false,
    cell: ({ row }) => formatDateTime(row.original.since),
  },
];

/** Everything that waits for a decision, of all modules; it is decided on the record's own screen. */
export default function ApprovalsScreen() {
  const [view, setView] = useState<"me" | "others">("me");
  const mine = view === "others";
  const list = useApprovals(mine);
  return (
    <>
      <PageHeader title={msg("approvals.title")} description={msg("approvals.intro")} />
      <QueryState query={list}>
        {(rows) => (
          <DataTable
            label={msg("approvals.title")}
            columns={
              mine ? columns.filter((c) => !("accessorKey" in c && c.accessorKey === "maker")) : columns
            }
            rows={rows}
            rowId={(w) => `${w.recordType} ${w.number} ${w.maker}`}
            toolbar={
              <Segmented
                label={msg("approvals.show")}
                options={[
                  { value: "me", label: msg("approvals.forMe") },
                  { value: "others", label: msg("approvals.forOthers") },
                ]}
                value={view}
                onChange={setView}
              />
            }
            empty={<EmptyState title={msg(mine ? "approvals.noneMine" : "approvals.none")} />}
          />
        )}
      </QueryState>
    </>
  );
}
