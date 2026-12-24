"use client";

import type { ApprovalStatus } from "@/lib/api/types";
import { msg } from "@/lib/i18n/msg";
import { isRefused } from "./posting";
import { Select, toast } from "./ui";

/** Records that are approved and then become one journal in the ledger (assets, payroll). */
interface JournalRecord {
  status: ApprovalStatus;
  journalId: string | null;
}

/** For the shared posting pieces: here a record is posted once it has its journal. */
export const posting = <T extends Pick<JournalRecord, "journalId">>(record: T) => ({
  ...record,
  postedAt: record.journalId,
});

/** After saving something new: waiting for approval, posted, or (said on its page) refused. */
export function toastSaved(record: JournalRecord & { number: string }) {
  if (record.status === "Pending") toast.success(msg("doc.sentForApproval", { number: record.number }));
  else if (record.journalId) toast.success(msg("doc.saved", { number: record.number }));
}

/** The filter above a list of them. */
export const views = {
  all: () => true,
  pending: (r: JournalRecord) => r.status === "Pending",
  refused: (r: JournalRecord) => isRefused(posting(r)),
};
export type View = keyof typeof views;

export function ViewSelect({ value, onChange }: { value: View; onChange: (view: View) => void }) {
  return (
    <Select aria-label={msg("common.show")} value={value} onChange={(e) => onChange(e.target.value as View)}>
      {(Object.keys(views) as View[]).map((v) => (
        <option key={v} value={v}>
          {msg(`records.view.${v}`)}
        </option>
      ))}
    </Select>
  );
}
