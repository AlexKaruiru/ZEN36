"use client";

import type { QueryKey } from "@tanstack/react-query";
import { useState } from "react";
import type { ApprovalStatus } from "@/lib/api/types";
import { msg } from "@/lib/i18n/msg";
import { ActionDialog } from "./action-dialog";
import { Alert, Badge, Button, StatusBadge, toast } from "./ui";
import { useCan } from "./workspace/workspace";

/**
 * Approving and posting are two steps for documents that go on to stock or the ledger: when those refuse (a closed month,
 * say), the document stays approved with the reason, and is posted again once that is put right.
 */
interface Posted {
  number: string;
  status: ApprovalStatus;
  postedAt: string | null;
  postingError: string | null;
}

export const isRefused = (d: Pick<Posted, "status" | "postedAt">) => d.status === "Approved" && !d.postedAt;

/** Approval first; after that, whether it is posted. */
export function PostingBadge({ record, done = msg("posting.posted") }: { record: Posted; done?: string }) {
  if (record.status !== "Approved") return <StatusBadge status={record.status} />;
  return record.postedAt ? (
    <Badge tone="success">{done}</Badge>
  ) : (
    <Badge tone="danger">{msg("posting.refused")}</Badge>
  );
}

/** Why it is not posted; nothing when all is well. */
export function PostingAlert({ record }: { record: Posted }) {
  if (!isRefused(record)) return null;
  return (
    <Alert tone="danger" title={msg("posting.refusedTitle")}>
      {record.postingError}
    </Alert>
  );
}

export function PostAgain({
  record,
  permission,
  post,
  refresh,
}: {
  record: Posted;
  permission: string;
  /** Answers the record as it is afterwards. */
  post: () => Promise<{ postingError?: string | null }>;
  refresh: QueryKey[];
}) {
  const allowed = useCan(permission);
  const [asking, setAsking] = useState(false);
  if (!allowed || !isRefused(record)) return null;
  return (
    <>
      <Button onClick={() => setAsking(true)}>{msg("posting.again")}</Button>
      <ActionDialog
        open={asking}
        onClose={() => setAsking(false)}
        title={`${msg("posting.again")}: ${record.number}`}
        description={msg("posting.againBody")}
        submitLabel={msg("posting.again")}
        action={post}
        refresh={refresh}
        onDone={({ postingError }) =>
          postingError
            ? toast.error(postingError)
            : toast.success(msg("doc.saved", { number: record.number }))
        }
      />
    </>
  );
}
