"use client";

import { useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { ProblemMessage } from "@/components/problem-message";
import { Button, Card, CardBody, CardFooter, PageHeader, toast } from "@/components/ui";
import { useSubmit } from "@/components/use-submit";
import { useScreenTab, useWorkspace } from "@/components/workspace/workspace";
import { bankApi } from "@/lib/api/ledger/bank";
import { msg } from "@/lib/i18n/msg";
import { blankEntry, EntryFields, entryRequest } from "./entry-form";

export default function NewBankEntryScreen() {
  const [draft, setDraft] = useState(blankEntry);
  const { busy, problem, run } = useSubmit();
  const { setUnsaved } = useScreenTab();
  const { open } = useWorkspace();
  const queries = useQueryClient();

  const save = run(async () => {
    const saved = await bankApi.createEntry(entryRequest(draft));
    const done = saved.status === "Pending" ? "doc.sentForApproval" : "doc.saved";
    toast.success(msg(done, { number: saved.number }));
    setDraft(blankEntry());
    setUnsaved(false);
    queries.invalidateQueries({ queryKey: ["ledger"] });
    queries.setQueryData(["ledger", "bank", "entry", saved.id], saved); // its tab shows it at once
    open(`/ledger/bank/entries/${saved.id}`);
  });

  return (
    <>
      <PageHeader title={msg("bank.newEntry")} description={msg("bank.newEntry.intro")} />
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
              {msg("bank.saveEntry")}
            </Button>
          </CardFooter>
        </form>
      </Card>
    </>
  );
}
