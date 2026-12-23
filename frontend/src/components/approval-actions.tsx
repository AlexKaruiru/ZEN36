"use client";

import type { QueryKey } from "@tanstack/react-query";
import { useState } from "react";
import type { ApprovalStatus } from "@/lib/api/types";
import { msg } from "@/lib/i18n/msg";
import { ActionDialog } from "./action-dialog";
import { Button, Field, Textarea, toast } from "./ui";
import { useCan, useWorkspace } from "./workspace/workspace";

interface ApprovalActionsProps {
  /** "INV-000012". */
  name: string;
  record: { status: ApprovalStatus; createdBy: string };
  /** The one that allows approving, e.g. "fin.ar.approve". */
  permission: string;
  /** What approving does: "It posts to the ledger." */
  effect: string;
  approve: (remarks: string | null) => Promise<unknown>;
  reject: (remarks: string | null) => Promise<unknown>;
  refresh: QueryKey[];
}

/** Approve and Reject for any record that needs a second person. Whoever entered it sees why they cannot. */
export function ApprovalActions({
  name,
  record,
  permission,
  effect,
  approve,
  reject,
  refresh,
}: ApprovalActionsProps) {
  const allowed = useCan(permission);
  const { userName } = useWorkspace();
  const [deciding, setDeciding] = useState<"approve" | "reject" | null>(null);
  const [remarks, setRemarks] = useState("");
  if (record.status !== "Pending") return null;
  if (record.createdBy.toLowerCase() === userName.toLowerCase()) {
    return <p className="text-muted text-sm sm:max-w-56 sm:text-right">{msg("approval.own")}</p>;
  }
  if (!allowed) return null;
  const approving = deciding === "approve";
  const close = () => {
    setDeciding(null);
    setRemarks("");
  };
  return (
    <>
      <Button variant="secondary" onClick={() => setDeciding("reject")}>
        {msg("approval.reject")}
      </Button>
      <Button onClick={() => setDeciding("approve")}>{msg("approval.approve")}</Button>
      {deciding && (
        <ActionDialog
          open
          onClose={close}
          title={msg(approving ? "approval.approveOne" : "approval.rejectOne", { name })}
          description={approving ? effect : msg("approval.rejectBody")}
          submitLabel={msg(approving ? "approval.approve" : "approval.reject")}
          danger={!approving}
          action={() => (approving ? approve : reject)(remarks.trim() || null)}
          refresh={refresh}
          onDone={() => toast.success(msg(approving ? "approval.approved" : "approval.rejected", { name }))}
        >
          <Field label={msg(approving ? "approval.remarks" : "approval.reason")} required={!approving}>
            <Textarea value={remarks} maxLength={500} onChange={(e) => setRemarks(e.target.value)} />
          </Field>
        </ActionDialog>
      )}
    </>
  );
}

/** Who entered it and who decided, for a record's <Facts>. */
export function approvalFacts(record: {
  createdBy: string;
  verifiedBy: string | null;
  verifierRemarks: string | null;
  status: ApprovalStatus;
}) {
  return [
    { label: msg("approval.enteredBy"), value: record.createdBy },
    {
      label: msg(record.status === "Rejected" ? "approval.rejectedBy" : "approval.approvedBy"),
      value: record.verifiedBy,
    },
    { label: msg("approval.remarks"), value: record.verifierRemarks },
  ];
}
