"use client";

import { useQuery } from "@tanstack/react-query";
import { useState } from "react";
import { useDocumentForm } from "@/components/documents/correct";
import { ProblemMessage } from "@/components/problem-message";
import { QueryState } from "@/components/query-state";
import { Button, Card, CardBody, CardFooter, Checkbox, Field, Input } from "@/components/ui";
import { useSubmit } from "@/components/use-submit";
import { useScreenTab } from "@/components/workspace/workspace";
import { quotesApi, type SalesQuote } from "@/lib/api/sales/quotes";
import { addDays, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { ChoiceSelect, useChoices } from "./pickers";
import { SaleLines, useSaleLines } from "./sale-lines";
import { paths } from "./shared";

const daysValid = 30;
const blank = () => ({
  isNew: false,
  customerCode: "",
  customerName: "",
  currencyCode: null as string | null,
  quoteDate: today(),
  validUntil: addDays(today(), daysValid),
  reference: "",
  notes: "",
});
const draftOf = (q: SalesQuote): ReturnType<typeof blank> => ({
  isNew: !q.customerCode,
  customerCode: q.customerCode ?? "",
  customerName: q.customerCode ? "" : q.customerName,
  currencyCode: q.currencyCode,
  quoteDate: q.quoteDate,
  validUntil: q.validUntil,
  reference: q.reference ?? "",
  notes: q.notes ?? "",
});

export default function NewQuoteScreen() {
  return <QuoteForm />;
}

export function CorrectQuoteScreen() {
  const id = useScreenTab().params.id ?? "";
  const quote = useQuery({ queryKey: ["sales", "quote", id], queryFn: () => quotesApi.one(id) });
  return <QueryState query={quote}>{(q) => <QuoteForm correcting={q} />}</QueryState>;
}

function QuoteForm({ correcting }: { correcting?: SalesQuote }) {
  const [quote, setQuote] = useState(() => (correcting ? draftOf(correcting) : blank()));
  const customerCode = quote.isNew ? "" : quote.customerCode;
  const { data: choices } = useChoices();
  const currency = quote.currencyCode ?? choices?.baseCurrencyCode ?? "";
  const lines = useSaleLines({
    saved: correcting?.lines,
    customerCode,
    currencyCode: quote.isNew && currency.length === 3 ? currency : undefined,
    date: quote.quoteDate,
  });
  const { busy, problem, run } = useSubmit();
  const form = useDocumentForm(correcting);
  const { setUnsaved } = useScreenTab();
  const set = (patch: Partial<typeof quote>) => setQuote((q) => ({ ...q, ...patch }));

  const save = run(async () => {
    const request = {
      customerCode: customerCode || null,
      customerName: quote.isNew ? quote.customerName.trim() : null,
      currencyCode: quote.isNew ? currency : null,
      quoteDate: quote.quoteDate,
      validUntil: quote.validUntil,
      reference: quote.reference || null,
      notes: quote.notes || null,
      lines: lines.request(),
      withOffers: lines.withOffers,
    };
    const saved = await (correcting ? quotesApi.correct(correcting.id, request) : quotesApi.create(request));
    setQuote(blank());
    lines.reset();
    form.done(saved, {
      path: `${paths.quotes}/${saved.id}`,
      queryKey: ["sales", "quote", saved.id],
      refresh: [["sales"]],
      said: msg("approval.approved", { name: saved.number }),
    });
  });

  return (
    <>
      {form.header(msg("quote.new"), msg("quote.new.intro"))}
      <Card>
        <form onSubmit={save}>
          <CardBody className="space-y-6">
            <Checkbox
              label={msg("quote.notCustomer")}
              checked={quote.isNew}
              onCheckedChange={(on) => set({ isNew: on === true })}
            />
            <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-[2fr_1fr_1fr]">
              {quote.isNew ? (
                <div className="grid grid-cols-[1fr_6rem] gap-4">
                  <Field label={msg("quote.for")} required>
                    <Input
                      value={quote.customerName}
                      maxLength={200}
                      onChange={(e) => set({ customerName: e.target.value })}
                    />
                  </Field>
                  <Field label={msg("doc.currency")} required>
                    <Input
                      value={currency}
                      pattern="[A-Z]{3}"
                      maxLength={3}
                      title={msg("currency.codeHint")}
                      onChange={(e) => set({ currencyCode: e.target.value.toUpperCase() })}
                    />
                  </Field>
                </div>
              ) : (
                <Field label={msg("ar.party")} required>
                  <ChoiceSelect
                    of="customers"
                    value={quote.customerCode}
                    onChange={(code) => set({ customerCode: code })}
                  />
                </Field>
              )}
              <Field label={msg("quote.date")} required>
                <Input
                  type="date"
                  value={quote.quoteDate}
                  onChange={(e) => set({ quoteDate: e.target.value })}
                />
              </Field>
              <Field label={msg("quote.validUntil")} required>
                <Input
                  type="date"
                  min={quote.quoteDate}
                  value={quote.validUntil}
                  onChange={(e) => set({ validUntil: e.target.value })}
                />
              </Field>
              {lines.hasStock && (
                <Field label={msg("so.itemAccount")} required>
                  <ChoiceSelect
                    of="incomeAccounts"
                    value={lines.itemAccountCode}
                    onChange={lines.setItemAccountCode}
                  />
                </Field>
              )}
              <Field label={msg("ledger.journal.reference")} hint={msg("quote.referenceHint")}>
                <Input
                  value={quote.reference}
                  maxLength={50}
                  onChange={(e) => set({ reference: e.target.value })}
                />
              </Field>
              <Field label={msg("doc.notes")} hint={msg("quote.notesHint")}>
                <Input value={quote.notes} maxLength={500} onChange={(e) => set({ notes: e.target.value })} />
              </Field>
            </div>
            <SaleLines
              of={lines}
              onChange={() => setUnsaved(true)}
              currency={
                quote.isNew
                  ? currency
                  : choices?.customers.find((c) => c.code === quote.customerCode)?.currencyCode
              }
            />
            <ProblemMessage problem={problem} />
          </CardBody>
          <CardFooter>
            <Button type="submit" loading={busy}>
              {form.submitLabel(msg("quote.save"))}
            </Button>
          </CardFooter>
        </form>
      </Card>
    </>
  );
}
