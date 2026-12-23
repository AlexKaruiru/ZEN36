"use client";

import { Plus, Trash2 } from "lucide-react";
import { msg } from "@/lib/i18n/msg";
import { Button } from "./ui";

/** For forms with lines (a journal, a budget, a posting rule). */
export function AddLine({ onClick, className }: { onClick: () => void; className?: string }) {
  return (
    <Button variant="soft" size="sm" onClick={onClick} className={className}>
      <Plus aria-hidden />
      {msg("ledger.journal.addLine")}
    </Button>
  );
}

export function RemoveLine({
  line,
  ...props
}: {
  /** Counted from 1. */
  line: number;
  disabled: boolean;
  onClick: () => void;
  className?: string;
}) {
  return (
    <Button variant="ghost" size="icon" aria-label={msg("ledger.journal.removeLine", { line })} {...props}>
      <Trash2 />
    </Button>
  );
}
