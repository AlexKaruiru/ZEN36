import type { ApprovalStatus } from "../api/types";
import { msg } from "../i18n/msg";

/** What is printed across a paper that does not count (yet), so that nobody takes it for the real one. */
export function markOf(record: {
  status: ApprovalStatus;
  state?: "Open" | "Closed" | "Cancelled";
}): string | null {
  if (record.state === "Cancelled") return msg("file.cancelled");
  if (record.status === "Approved") return null;
  return msg(record.status === "Rejected" ? "file.rejected" : "file.notApproved");
}

/** Who made and approved it, for papers that stay in the company. */
export const approvalLines = (record: { createdBy: string | null; verifiedBy: string | null }) => [
  { label: msg("approval.enteredBy"), value: record.createdBy },
  { label: msg("approval.approvedBy"), value: record.verifiedBy },
];
