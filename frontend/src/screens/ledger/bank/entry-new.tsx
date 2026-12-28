"use client";

import { useQuery } from "@tanstack/react-query";
import { useState } from "react";
import { useDocumentForm } from "@/components/documents/correct";
import { ProblemMessage } from "@/components/problem-message";
import { QueryState } from "@/components/query-state";
import { Button, Card, CardBody, CardFooter } from "@/components/ui";
import { useSubmit } from "@/components/use-submit";
import { useScreenTab } from "@/components/workspace/workspace";
import { type BankEntry, bankApi } from "@/lib/api/ledger/bank";
import { msg } from "@/lib/i18n/msg";
import { blankEntry, EntryFields, entryDraft, entryRequest } from "./entry-form";

export default function NewBankEntryScreen() {
  return <EntryForm />;
}

export function CorrectBankEntryScreen() {
  const id = useScreenTab().params.id ?? "";
  const entry = useQuery({ queryKey: ["ledger", "bank", "entry", id], queryFn: () => bankApi.entry(id) });
  return <QueryState query={entry}>{(e) => <EntryForm correcting={e} />}</QueryState>;
}

function EntryForm({ correcting }: { correcting?: BankEntry }) {
  const [draft, setDraft] = useState(() => (correcting ? entryDraft(correcting) : blankEntry()));
  const { busy, problem, run } = useSubmit();
  const form = useDocumentForm(correcting);
  const { setUnsaved } = useScreenTab();

  const save = run(async () => {
    const request = entryRequest(draft);
    const saved = await (correcting
      ? bankApi.correctEntry(correcting.id, request)
      : bankApi.createEntry(request));
    setDraft(blankEntry());
    form.done(saved, {
      path: `/ledger/bank/entries/${saved.id}`,
      queryKey: ["ledger", "bank", "entry", saved.id],
      refresh: [["ledger"]],
      said: msg("doc.saved", { number: saved.number }),
    });
  });

  return (
    <>
      {form.header(msg("bank.newEntry"), msg("bank.newEntry.intro"))}
      <Card className="max-w-4xl">
        <form onSubmit={save}>
          <CardBody className="space-y-6">
            <EntryFields
              value={draft}
              onChange={(patch) => {
                setDraft((d) => ({ ...d, ...patch }));
                setUnsaved(true);
              }}
            />
            <ProblemMessage problem={problem} />
          </CardBody>
          <CardFooter>
            <Button type="submit" loading={busy}>
              {form.submitLabel(msg("bank.saveEntry"))}
            </Button>
          </CardFooter>
        </form>
      </Card>
    </>
  );
}
