"use client";

import { useQuery } from "@tanstack/react-query";
import { useState } from "react";
import { useDocumentForm } from "@/components/documents/correct";
import { DocumentLines, draftLines, emptyLine } from "@/components/ledger/document-lines";
import { PartySelect, type Side, useParties } from "@/components/ledger/trade";
import { ProblemMessage } from "@/components/problem-message";
import { QueryState } from "@/components/query-state";
import { Button, Card, CardBody, CardFooter, Field, Input } from "@/components/ui";
import { useSubmit } from "@/components/use-submit";
import { useScreenTab } from "@/components/workspace/workspace";
import type { TradeDocument } from "@/lib/api/ledger/trade";
import { addDays, formatDate, parseAmount, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";

const blank = () => ({ partyCode: "", partyNumber: "", date: today(), reference: "", description: "" });

const draftOf = (d: TradeDocument): ReturnType<typeof blank> => ({
  partyCode: d.partyCode,
  partyNumber: d.partyNumber ?? "",
  date: d.date,
  reference: d.reference ?? "",
  description: d.description,
});

export const NewDocumentScreen = ({ side }: { side: Side }) => <DocumentForm side={side} />;

export function CorrectDocumentScreen({ side }: { side: Side }) {
  const id = useScreenTab().params.id ?? "";
  const document = useQuery({
    queryKey: ["ledger", side.key, "document", id],
    queryFn: () => side.api.document(id),
  });
  return <QueryState query={document}>{(d) => <DocumentForm side={side} correcting={d} />}</QueryState>;
}

function DocumentForm({ side, correcting }: { side: Side; correcting?: TradeDocument }) {
  const [document, setDocument] = useState(() => (correcting ? draftOf(correcting) : blank()));
  const [lines, setLines] = useState(() =>
    correcting ? draftLines(correcting.lines, (l) => l.accountCode) : [emptyLine()],
  );
  const { busy, problem, run } = useSubmit();
  const form = useDocumentForm(correcting);
  const { setUnsaved } = useScreenTab();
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
    const request = {
      ...document,
      reference: document.reference || null,
      lines: lines.map((l) => ({
        description: l.description,
        accountCode: l.accountCode,
        quantity: parseAmount(l.quantity),
        unitPrice: parseAmount(l.unitPrice),
        taxCode: l.taxCode || null,
      })),
    };
    const saved = await (correcting
      ? side.api.correctDocument(correcting.id, request)
      : side.api.createDocument(request));
    setDocument(blank());
    setLines([emptyLine()]);
    form.done(saved, {
      path: `${side.paths.documents}/${saved.id}`,
      queryKey: ["ledger", side.key, "document", saved.id],
      refresh: [["ledger"]],
      said: msg("doc.saved", { number: saved.number }),
    });
  });

  return (
    <>
      {form.header(msg(`${side.key}.newDocument`), msg(`${side.key}.newDocument.intro`))}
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
              {form.submitLabel(msg(`${side.key}.saveDocument`))}
            </Button>
          </CardFooter>
        </form>
      </Card>
    </>
  );
}
