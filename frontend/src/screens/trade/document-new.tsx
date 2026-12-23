"use client";

import { useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { DocumentLines, emptyLine } from "@/components/ledger/document-lines";
import { PartySelect, type Side, useParties } from "@/components/ledger/trade";
import { ProblemMessage } from "@/components/problem-message";
import { Button, Card, CardBody, CardFooter, Field, Input, PageHeader, toast } from "@/components/ui";
import { useSubmit } from "@/components/use-submit";
import { useScreenTab, useWorkspace } from "@/components/workspace/workspace";
import { addDays, formatDate, parseAmount, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";

const blank = () => ({ partyCode: "", partyNumber: "", date: today(), reference: "", description: "" });

export function NewDocumentScreen({ side }: { side: Side }) {
  const [document, setDocument] = useState(blank);
  const [lines, setLines] = useState(() => [emptyLine()]);
  const { busy, problem, run } = useSubmit();
  const { setUnsaved } = useScreenTab();
  const { open } = useWorkspace();
  const queries = useQueryClient();
  const { data: parties = [] } = useParties(side);
  const party = parties.find((c) => c.code === document.partyCode);
  const set = (patch: Partial<typeof document>) => setDocument((i) => ({ ...i, ...patch }));
  const hint =
    party && document.date
      ? msg("party.termsHint", {
          currency: party.currencyCode,
          due: formatDate(addDays(document.date, party.paymentTermsDays)),
        })
      : undefined;

  const save = run(async () => {
    const saved = await side.api.createDocument({
      ...document,
      reference: document.reference || null,
      lines: lines.map((l) => ({
        description: l.description,
        accountCode: l.accountCode,
        quantity: parseAmount(l.quantity),
        unitPrice: parseAmount(l.unitPrice),
        taxCode: l.taxCode || null,
      })),
    });
    const done = saved.status === "Pending" ? "doc.sentForApproval" : "doc.saved";
    toast.success(msg(done, { number: saved.number }));
    setDocument(blank());
    setLines([emptyLine()]);
    setUnsaved(false);
    queries.invalidateQueries({ queryKey: ["ledger"] });
    queries.setQueryData(["ledger", side.key, "document", saved.id], saved); // its tab shows it at once
    open(`${side.paths.documents}/${saved.id}`);
  });

  return (
    <>
      <PageHeader title={msg(`${side.key}.newDocument`)} description={msg(`${side.key}.newDocument.intro`)} />
      <Card>
        <form onSubmit={save}>
          <CardBody className="space-y-6">
            <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-[2fr_1fr_1fr]">
              <Field label={msg(`${side.key}.party`)} required hint={hint}>
                <PartySelect
                  side={side}
                  value={document.partyCode}
                  onChange={(partyCode) => set({ partyCode })}
                />
              </Field>
              <Field label={msg("ledger.journal.date")} required>
                <Input type="date" value={document.date} onChange={(e) => set({ date: e.target.value })} />
              </Field>
              {side.hasPartyNumber && (
                <Field label={msg("doc.partyNumber")} required>
                  <Input
                    value={document.partyNumber}
                    maxLength={50}
                    onChange={(e) => set({ partyNumber: e.target.value })}
                  />
                </Field>
              )}
              <Field label={msg("ledger.journal.reference")} hint={msg(`${side.key}.referenceHint`)}>
                <Input
                  value={document.reference}
                  maxLength={50}
                  onChange={(e) => set({ reference: e.target.value })}
                />
              </Field>
              <Field
                label={msg("ledger.journal.description")}
                required
                className={side.hasPartyNumber ? "sm:col-span-2" : "sm:col-span-2 lg:col-span-3"}
              >
                <Input
                  value={document.description}
                  maxLength={200}
                  onChange={(e) => set({ description: e.target.value })}
                />
              </Field>
            </div>
            <DocumentLines
              lines={lines}
              onChange={(next) => {
                setLines(next);
                setUnsaved(true);
              }}
              accountType={side.lineAccounts}
              tax={side.tax}
              currency={party?.currencyCode}
            />
            <ProblemMessage problem={problem} />
          </CardBody>
          <CardFooter>
            <Button type="submit" loading={busy}>
              {msg(`${side.key}.saveDocument`)}
            </Button>
          </CardFooter>
        </form>
      </Card>
    </>
  );
}
