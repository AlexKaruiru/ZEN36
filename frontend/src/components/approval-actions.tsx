"use client";

import { type QueryKey, useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { toProblem } from "@/lib/api/problem";
import type { ApprovalStatus } from "@/lib/api/types";
import { msg } from "@/lib/i18n/msg";
import { ActionDialog } from "./action-dialog";
import { Button, Field, Textarea, toast } from "./ui";
import { useCan, useWorkspace } from "./workspace/workspace";

interface ApprovalActionsProps {
  /** "INV-000012". */
  name: string;
  /** `changedBy`: whoever corrected it last, for records that can be corrected; else `createdBy` counts. */
  record: { status: ApprovalStatus; createdBy: string | null; changedBy?: string | null };
  /** The one that allows approving, e.g. "fin.ar.approve". */
  permission: string;
  /** What approving does: "It posts to the ledger." */
  effect: string;
  approve: (remarks: string | null) => Promise<unknown>;
  reject: (remarks: string | null) => Promise<unknown>;
  /** For records that can be corrected: back to whoever entered it. */
  sendBack?: (remarks: string | null) => Promise<unknown>;
  /** What rejecting does; the default is for documents, which cannot be changed. */
  rejectEffect?: string;
  /** Approving needs a reason too: something is wrong and the approver lets it pass. */
  reasonToApprove?: boolean;
  /** False when the backend keeps no remarks with an approval. */
  remarksOnApprove?: boolean;
  /** "sm" inside a table. */
  size?: "sm";
  refresh: QueryKey[];
}

export type Decision = "approve" | "reject" | "return";

const texts = {
  approve: { ask: "approval.approveOne", act: "approval.approve", done: "approval.approved" },
  reject: { ask: "approval.rejectOne", act: "approval.reject", done: "approval.rejected" },
  return: { ask: "approval.returnOne", act: "approval.return", done: "approval.returned" },
} as const;

/** Approve and Reject for any record that needs a second person. Whoever entered it sees why they cannot. */
export function ApprovalActions({
  name,
  record,
  permission,
  effect,
  approve,
  reject,
  sendBack,
  rejectEffect = msg("approval.rejectBody"),
  reasonToApprove = false,
  remarksOnApprove = true,
  size,
  refresh,
}: ApprovalActionsProps) {
  const allowed = useCan(permission);
  const { userName } = useWorkspace();
  const [deciding, setDeciding] = useState<Decision | null>(null);
  const [remarks, setRemarks] = useState("");
  const queries = useQueryClient();
  if (record.status !== "Pending") return null;
  if ((record.changedBy ?? record.createdBy)?.toLowerCase() === userName.toLowerCase()) {
    return <p className="text-muted text-sm sm:max-w-56 sm:text-right">{msg("approval.own")}</p>;
  }
  if (!allowed) return null;
  const approving = deciding === "approve";
  const reasonNeeded = !approving || reasonToApprove;
  const { ask, act, done } = texts[deciding ?? "approve"];
  const effects = { approve: effect, reject: rejectEffect, return: msg("approval.returnBody") };
  const actions = { approve, reject, return: sendBack ?? reject };
  const close = () => {
    setDeciding(null);
    setRemarks("");
  };
  const decide = async (decision: Decision) => {
    try {
      return await actions[decision](remarks.trim() || null);
    } catch (error) {
      const problem = toProblem(error);
      // Corrected in the meantime: away with the question, so the new version is looked at first.
      if (problem.code === "audit.changed_since_seen") {
        for (const queryKey of refresh) queries.invalidateQueries({ queryKey });
        close();
        toast.error(msg("correct.meanwhile", { name }));
      }
      throw error;
    }
  };
  return (
    <>
      {(sendBack ? (["reject", "return"] as const) : (["reject"] as const)).map((d) => (
        <Button key={d} variant="secondary" size={size} onClick={() => setDeciding(d)}>
          {msg(texts[d].act)}
        </Button>
      ))}
      <Button size={size} onClick={() => setDeciding("approve")}>
        {msg("approval.approve")}
      </Button>
      {deciding && (
        <ActionDialog
          open
          onClose={close}
          title={msg(ask, { name })}
          description={effects[deciding]}
          submitLabel={msg(act)}
          danger={deciding === "reject"}
          action={() => decide(deciding)}
          refresh={refresh}
          onDone={() => toast.success(msg(done, { name }))}
        >
          {(!approving || remarksOnApprove) && (
            <Field label={msg(reasonNeeded ? "approval.reason" : "approval.remarks")} required={reasonNeeded}>
              <Textarea value={remarks} maxLength={500} onChange={(e) => setRemarks(e.target.value)} />
            </Field>
          )}
        </ActionDialog>
      )}
    </>
  );
}

interface ChangeApprovalProps
  extends Pick<ApprovalActionsProps, "name" | "permission" | "effect" | "size" | "refresh"> {
  record: { status: ApprovalStatus; changedBy: string | null };
  decide: (decision: Decision, remarks: string | null) => Promise<unknown>;
}

/** The same for set-up records and budgets, which can be corrected: each change needs approval again. */
export function ChangeApproval({ record, decide, ...props }: ChangeApprovalProps) {
  return (
    <ApprovalActions
      {...props}
      record={{ status: record.status, createdBy: record.changedBy }}
      approve={(remarks) => decide("approve", remarks)}
      reject={(remarks) => decide("reject", remarks)}
      sendBack={(remarks) => decide("return", remarks)}
      rejectEffect={msg("approval.rejectChange")}
    />
  );
}

/** The same for records with `changedBy` (unknown on old ones: `Facts` then leaves the line out). */
export const changeFacts = ({
  changedBy,
  ...record
}: Omit<Parameters<typeof approvalFacts>[0], "createdBy"> & { changedBy: string | null }) =>
  approvalFacts({ ...record, createdBy: changedBy });

/** Who entered it and who decided, for a record's <Facts>. */
export function approvalFacts(record: {
  createdBy: string | null;
  changedBy?: string | null;
  verifiedBy: string | null;
  verifierRemarks: string | null;
  status: ApprovalStatus;
}) {
  return [
    { label: msg("approval.enteredBy"), value: record.createdBy },
    {
      label: msg("correct.by"),
      value: record.changedBy !== record.createdBy ? record.changedBy : null,
    },
    {
      label: msg(
        record.status === "Rejected"
          ? "approval.rejectedBy"
          : record.status === "Returned"
            ? "approval.returnedBy"
            : "approval.approvedBy",
      ),
      value: record.verifiedBy,
    },
    { label: msg("approval.remarks"), value: record.verifierRemarks },
  ];
}
