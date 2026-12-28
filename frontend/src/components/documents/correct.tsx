"use client";

import { type QueryKey, useQueryClient } from "@tanstack/react-query";
import { useEffect } from "react";
import { Button, PageHeader, toast } from "@/components/ui";
import { useCan, useScreenTab, useWorkspace } from "@/components/workspace/workspace";
import type { ApprovalStatus } from "@/lib/api/types";
import { msg } from "@/lib/i18n/msg";

interface CorrectButtonProps {
  /** `sourceModule`: made by another module, which has the record it belongs to. */
  record: { status: ApprovalStatus; sourceModule?: string | null };
  permission: string;
  /** Of the record; its form is at "/correct" below it. */
  path: string;
}

/** Opens the form of a record that still waits for approval, filled in with what it says now. */
export function CorrectButton({ record, permission, path }: CorrectButtonProps) {
  const allowed = useCan(permission);
  const { open } = useWorkspace();
  const waiting = record.status === "Pending" || record.status === "Returned";
  if (!allowed || !waiting || record.sourceModule) return null;
  return (
    <Button variant="secondary" onClick={() => open(`${path}/correct`)}>
      {msg("correct.action")}
    </Button>
  );
}

interface Saved {
  number: string;
  status: ApprovalStatus;
}

/**
 * For a form that enters a new document or corrects one that waits. `header` replaces the title of a new one, and `done`
 * is the end of a save: it says what happened, shows the document, and closes the form's tab when it was a correction.
 */
export function useDocumentForm(correcting: { number: string } | undefined) {
  const { setTitle, setUnsaved, close } = useScreenTab();
  const { open } = useWorkspace();
  const queries = useQueryClient();
  const number = correcting?.number;
  useEffect(() => {
    if (number) setTitle(msg("correct.title", { number }));
  }, [setTitle, number]);

  return {
    header: (title: string, intro: string) => (
      <PageHeader
        title={number ? msg("correct.title", { number }) : title}
        description={number ? msg("correct.intro") : intro}
      />
    ),
    submitLabel: (label: string) => (number ? msg("correct.save") : label),
    done: (
      saved: Saved,
      /** `said`: when it was approved at once; null when its own page tells. */
      to: { path: string; queryKey: QueryKey; refresh: QueryKey[]; said: string | null },
    ) => {
      const text =
        saved.status === "Pending" ? msg("doc.sentForApproval", { number: saved.number }) : to.said;
      if (text) toast.success(text);
      setUnsaved(false);
      for (const queryKey of to.refresh) queries.invalidateQueries({ queryKey });
      queries.setQueryData(to.queryKey, saved); // its tab shows it at once
      if (number) close();
      open(to.path);
    },
  };
}
