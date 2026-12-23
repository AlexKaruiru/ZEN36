"use client";

import { type QueryKey, useMutation, useQueryClient } from "@tanstack/react-query";
import type { FormEvent, ReactNode } from "react";
import { toProblem } from "@/lib/api/problem";
import { msg } from "@/lib/i18n/msg";
import { ProblemMessage } from "./problem-message";
import { Button, Dialog, OverlayClose } from "./ui";

interface ActionDialogProps<T> {
  open: boolean;
  onClose: () => void;
  title: ReactNode;
  description?: ReactNode;
  /** On the button that does it: "Reverse journal", not "OK". */
  submitLabel: string;
  danger?: boolean;
  /** Not ready to be sent, e.g. a file with mistakes. */
  disabled?: boolean;
  /** The call. When the backend refuses, the reason shows in the dialog and what was typed stays. */
  action: () => Promise<T>;
  /** Everything loaded under these keys is out of date afterwards, on every open tab. */
  refresh?: QueryKey[];
  onDone?: (result: T) => void;
  /** The fields; leave out for a plain "are you sure?". */
  children?: ReactNode;
}

/** A dialog that does one thing to the backend: with fields or just a question. Handles busy, refused and done. */
export function ActionDialog<T>({
  open,
  onClose,
  action,
  refresh = [],
  onDone,
  ...props
}: ActionDialogProps<T>) {
  const { title, description, submitLabel, danger, disabled, children } = props;
  const queries = useQueryClient();
  const run = useMutation({
    mutationFn: action,
    onSuccess: (result) => {
      for (const queryKey of refresh) queries.invalidateQueries({ queryKey });
      onClose();
      onDone?.(result);
    },
  });
  const close = () => {
    if (run.isPending) return; // it cannot be taken back any more: wait for the answer
    run.reset();
    onClose();
  };
  const submit = (event: FormEvent) => {
    event.preventDefault();
    if (!run.isPending) run.mutate();
  };
  return (
    <Dialog open={open} onOpenChange={(next) => !next && close()} title={title} description={description}>
      <form onSubmit={submit} data-unsaved-ignore className="space-y-4 pb-3">
        {children}
        <ProblemMessage problem={run.error ? toProblem(run.error) : null} />
        <div className="flex flex-col-reverse gap-2 pt-1 sm:flex-row sm:justify-end">
          <OverlayClose disabled={run.isPending}>{msg("common.cancel")}</OverlayClose>
          <Button
            type="submit"
            variant={danger ? "danger" : "primary"}
            loading={run.isPending}
            disabled={disabled}
          >
            {submitLabel}
          </Button>
        </div>
      </form>
    </Dialog>
  );
}
