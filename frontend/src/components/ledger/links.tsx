"use client";

import { TextLink } from "@/components/ui";
import { ScreenLink } from "@/components/workspace/workspace";
import { msg } from "@/lib/i18n/msg";

/** From a document to what it posted. */
export function JournalLink({ id }: { id: string }) {
  return (
    <TextLink asChild>
      <ScreenLink href={`/ledger/journals/${id}`}>{msg("ledger.journal.open")}</ScreenLink>
    </TextLink>
  );
}
