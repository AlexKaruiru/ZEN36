"use client";

import { useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { Field, Textarea, toast } from "@/components/ui";
import { msg } from "@/lib/i18n/msg";
import { refresh } from "./shared";

/** Takes back a record that was entered by mistake, and says why. */
export function CancelDialog({
  number,
  description,
  action,
  onClose,
}: {
  number: string;
  description: string;
  action: (reason: string) => Promise<unknown>;
  onClose: () => void;
}) {
  const [reason, setReason] = useState("");
  return (
    <ActionDialog
      open
      danger
      onClose={onClose}
      title={msg("hr.cancelRecord", { number })}
      description={description}
      submitLabel={msg("hr.cancelRecord.do")}
      disabled={!reason.trim()}
      action={() => action(reason.trim())}
      refresh={refresh}
      onDone={() => toast.success(msg("hr.cancelRecord.done", { number }))}
    >
      <Field label={msg("hr.leave.cancelReason")} required>
        <Textarea value={reason} maxLength={500} onChange={(e) => setReason(e.target.value)} />
      </Field>
    </ActionDialog>
  );
}
