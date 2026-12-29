"use client";

import { useQuery } from "@tanstack/react-query";
import { useState } from "react";
import { useDocumentForm } from "@/components/documents/correct";
import { DocumentLines, draftLines, emptyLine } from "@/components/ledger/document-lines";
import { PartySelect, type Side, useParties } from "@/components/ledger/trade";
import { ProblemMessage } from "@/components/problem-message";
import { QueryState } from "@/components/query-state";
import { Button, Card, CardBody, CardFooter, Combobox, Field, Input } from "@/components/ui";
import { useSubmit } from "@/components/use-submit";
import { useScreenTab } from "@/components/workspace/workspace";
import type { TradeDocument, TradeNote } from "@/lib/api/ledger/trade";
import { formatDate, formatMoney, parseAmount, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";

const blank = () => ({ partyCode: "", documentId: "", partyNumber: "", date: today(), description: "" });
type Draft = ReturnType<typeof blank>;

const draftOf = (n: TradeNote): Draft => ({
  partyCode: n.partyCode,
  documentId: n.documentId ?? "",
  partyNumber: n.partyNumber ?? "",
  date: n.date,
  description: n.description,
});

const linesOf = (from: Pick<TradeDocument | TradeNote, "lines">) =>
  draftLines<TradeNote["lines"][number]>(from.lines, (l) => l.accountCode);

export const NewNoteScreen = ({ side }: { side: Side }) => <NoteForm side={side} />;

/** Opened from an invoice or bill: a note for all of it, to be changed where only a part is taken back. */
export function CreditDocumentScreen({ side }: { side: Side }) {
  const id = useScreenTab().params.id ?? "";
  const document = useQuery({
    queryKey: ["ledger", side.key, "document", id],
    queryFn: () => side.api.document(id),
  });
  return <QueryState query={document}>{(d) => <NoteForm side={side} document={d} />}</QueryState>;
}

export function CorrectNoteScreen({ side }: { side: Side }) {
  const id = useScreenTab().params.id ?? "";
  const note = useQuery({
    queryKey: ["ledger", side.key, "note", id],
    queryFn: () => side.api.note(id),
  });
  return <QueryState query={note}>{(n) => <NoteForm side={side} correcting={n} />}</QueryState>;
}

interface NoteFormProps {
  side: Side;
  document?: TradeDocument;
  correcting?: TradeNote;
}

function NoteForm({ side, document, correcting }: NoteFormProps) {
  const [note, setNote] = useState<Draft>(() => {
    if (correcting) return draftOf(correcting);
    return document ? { ...blank(), partyCode: document.partyCode, documentId: document.id } : blank();
  });
  const [lines, setLines] = useState(() => {
    const from = correcting ?? document;
    return from ? linesOf(from) : [emptyLine()];
  });
  const { busy, problem, run } = useSubmit();
  const form = useDocumentForm(correcting);
  const { setUnsaved, close } = useScreenTab();
  const { data: parties = [] } = useParties(side);
  const party = parties.find((p) => p.code === note.partyCode);
  const { data: documents = [] } = useQuery({
    queryKey: ["ledger", side.key, "documents", { party: note.partyCode }],
    queryFn: () => side.api.documents({ party: note.partyCode }),
    enabled: note.partyCode !== "",
  });
  const set = (patch: Partial<Draft>) => setNote((n) => ({ ...n, ...patch }));
  const posted = documents.filter((d) => d.journalId && d.amountCredited < d.grossTotal);
  // The one opened from may be older than the newest 1000 of the list.
  const choices = document && !posted.some((d) => d.id === document.id) ? [document, ...posted] : posted;
  const chosen = choices.find((d) => d.id === note.documentId);

  const save = run(async () => {
    const saved = await side.api.saveNote(correcting?.id ?? null, {
      partyCode: note.partyCode,
      date: note.date,
      documentId: note.documentId || null,
      partyNumber: note.partyNumber || null,
      description: note.description,
      lines: lines.map((l) => ({
        description: l.description,
        accountCode: l.accountCode,
        quantity: parseAmount(l.quantity),
        unitPrice: parseAmount(l.unitPrice),
        taxCode: l.taxCode || null,
      })),
    });
    if (document) {
      // Left open and filled in, this tab would invite a second note for the same thing.
      setUnsaved(false);
      close();
    } else {
      setNote(blank());
      setLines([emptyLine()]);
    }
    form.done(saved, {
      path: `${side.paths.notes}/${saved.id}`,
      queryKey: ["ledger", side.key, "note", saved.id],
      refresh: [["ledger"]],
      said: msg("doc.saved", { number: saved.number }),
    });
  });

  return (
    <>
      {form.header(msg(`${side.key}.newNote`), msg(`${side.key}.newNote.intro`))}
      <Card>
        <form onSubmit={save}>
          <CardBody className="space-y-6">
            <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-[2fr_2fr_1fr]">
              <Field label={msg(`${side.key}.party`)} required>
                <PartySelect
                  side={side}
                  includeInactive
                  value={note.partyCode}
                  onChange={(partyCode) => set({ partyCode, documentId: "" })}
                />
              </Field>
              <Field
                label={msg(`${side.key}.forDocument`)}
                hint={
                  chosen
                    ? msg("note.canCredit", {
                        amount: formatMoney(chosen.grossTotal - chosen.amountCredited),
                        number: chosen.number,
                      })
                    : msg(`${side.key}.forDocumentHint`)
                }
              >
                <Combobox
                  disabled={!note.partyCode}
                  value={note.documentId}
                  onChange={(documentId) => {
                    set({ documentId });
                    const next = choices.find((d) => d.id === documentId);
                    if (next) setLines(linesOf(next));
                  }}
                  placeholder={msg("note.standalone")}
                  options={choices.map((d) => ({
                    value: d.id,
                    label: `${d.number} ${d.description}`,
                    hint: `${formatDate(d.date)}, ${formatMoney(d.grossTotal)}`,
                  }))}
                />
              </Field>
              <Field label={msg("ledger.journal.date")} required>
                <Input type="date" value={note.date} onChange={(e) => set({ date: e.target.value })} />
              </Field>
              <Field
                label={msg("note.why")}
                required
                className={side.hasPartyNumber ? "" : "sm:col-span-2 lg:col-span-3"}
              >
                <Input
                  value={note.description}
                  maxLength={200}
                  onChange={(e) => set({ description: e.target.value })}
                />
              </Field>
              {side.hasPartyNumber && (
                <Field label={msg("ap.partyNoteNumber")}>
                  <Input
                    value={note.partyNumber}
                    maxLength={50}
                    onChange={(e) => set({ partyNumber: e.target.value })}
                  />
                </Field>
              )}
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
              {form.submitLabel(msg(`${side.key}.saveNote`))}
            </Button>
          </CardFooter>
        </form>
      </Card>
    </>
  );
}
