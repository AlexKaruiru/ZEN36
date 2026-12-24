"use client";

import { useEffect, useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { ApprovalActions } from "@/components/approval-actions";
import { ChangeBadges } from "@/components/change-badges";
import { QueryState } from "@/components/query-state";
import {
  Alert,
  Button,
  Card,
  CardBody,
  EmptyState,
  Facts,
  Field,
  PageHeader,
  Textarea,
  toast,
} from "@/components/ui";
import { useCan, useScreenTab } from "@/components/workspace/workspace";
import { type AccessRequest, bankingApi } from "@/lib/api/banking/banking";
import { formatDateTime } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { RequestBadge, refresh, SendButton, useChoices, useRequests, useUsers } from "./shared";

export default function RequestScreen() {
  const number = decodeURIComponent(useScreenTab().params.id ?? "");
  const requests = useRequests();
  return (
    <QueryState query={requests}>
      {(all) => {
        const request = all.find((r) => r.number === number);
        return request ? (
          <RequestPage request={request} />
        ) : (
          <EmptyState title={msg("banking.request.missing")} />
        );
      }}
    </QueryState>
  );
}

function RequestPage({ request: r }: { request: AccessRequest }) {
  const { setTitle } = useScreenTab();
  useEffect(() => setTitle(r.number), [setTitle, r.number]);
  const canApprove = useCan("bnk.access.approve");
  const { data: choices } = useChoices();
  const { data: users } = useUsers();
  const [rejecting, setRejecting] = useState(false);
  // While it is open, the approver sees what the user has now next to what is asked.
  const now = users?.find((u) => u.staffCode === r.staffCode);
  const compare = r.kind === "Change" && now && (r.status === "PendingApproval" || r.status === "Failed");
  const staff = choices?.staff.find((s) => s.code.toUpperCase() === r.staffCode);
  return (
    <>
      <PageHeader
        title={
          <span className="flex flex-wrap items-center gap-3">
            {msg(`banking.kind.${r.kind}`)}: {r.name}
            <RequestBadge status={r.status} />
          </span>
        }
        description={r.number}
        actions={
          <>
            <ApprovalActions
              name={r.number}
              record={{
                status: r.status === "PendingApproval" ? "Pending" : "Approved",
                createdBy: r.requestedBy,
              }}
              permission="bnk.access.approve"
              effect={msg("banking.request.approveEffect")}
              rejectEffect={msg("banking.request.rejectEffect")}
              remarksOnApprove={false}
              approve={() => bankingApi.approve(r.number)}
              reject={(reason) => bankingApi.reject(r.number, reason ?? "")}
              refresh={refresh}
            />
            {r.status === "Failed" && r.kind !== "Disable" && canApprove && (
              <Button variant="secondary" onClick={() => setRejecting(true)}>
                {msg("approval.reject")}
              </Button>
            )}
            {r.status === "Failed" && <SendButton retry={r.number} />}
            {r.status === "Approved" && <SendButton />}
          </>
        }
      />
      <div className="space-y-6">
        {r.lastError && (
          <Alert tone={r.status === "Failed" ? "danger" : "warning"} title={msg("banking.request.why")}>
            {r.lastError}
          </Alert>
        )}
        {r.status === "Approved" && choices?.linkOn === false && (
          <Alert tone="warning">{msg("banking.linkOff", { system: choices.systemName })}</Alert>
        )}
        <Card>
          <CardBody>
            <Facts
              items={[
                { label: msg("banking.staffCode"), value: r.staffCode },
                { label: msg("banking.job"), value: staff?.jobTitle },
                { label: msg("banking.why"), value: msg(`banking.reason.${r.reason}`) },
                {
                  label: msg("banking.branch"),
                  value:
                    compare && now.coreBranchCode !== r.coreBranchCode
                      ? msg("banking.branchChange", { from: now.coreBranchCode, to: r.coreBranchCode })
                      : r.coreBranchCode,
                },
                { label: msg("banking.userId"), value: r.coreUserId },
                {
                  label: msg("banking.roles"),
                  value: <ChangeBadges now={compare ? now.roles : r.roles} next={compare ? r.roles : null} />,
                  wide: true,
                },
                { label: msg("ledger.col.memo"), value: r.note, wide: true },
                { label: msg("banking.raisedBy"), value: r.requestedBy },
                { label: msg("banking.raisedAt"), value: formatDateTime(r.createdAt) },
                {
                  label: msg(r.status === "Rejected" ? "approval.rejectedBy" : "approval.approvedBy"),
                  value: r.approvedBy,
                },
                {
                  label: msg("banking.completedAt"),
                  value: r.completedAt && formatDateTime(r.completedAt),
                },
                { label: msg("banking.attempts"), value: r.attempts > 1 && r.attempts },
              ]}
            />
          </CardBody>
        </Card>
      </div>
      {rejecting && <RejectDialog request={r} onClose={() => setRejecting(false)} />}
    </>
  );
}

function RejectDialog({ request: r, onClose }: { request: AccessRequest; onClose: () => void }) {
  const [reason, setReason] = useState("");
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("approval.rejectOne", { name: r.number })}
      description={msg("banking.request.rejectEffect")}
      submitLabel={msg("approval.reject")}
      danger
      action={() => bankingApi.reject(r.number, reason)}
      refresh={refresh}
      onDone={() => toast.success(msg("approval.rejected", { name: r.number }))}
    >
      <Field label={msg("approval.reason")} required>
        <Textarea value={reason} maxLength={300} onChange={(e) => setReason(e.target.value)} />
      </Field>
    </ActionDialog>
  );
}
