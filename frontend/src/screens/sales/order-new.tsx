"use client";

import { useQuery } from "@tanstack/react-query";
import { useState } from "react";
import { useDocumentForm } from "@/components/documents/correct";
import { ProblemMessage } from "@/components/problem-message";
import { QueryState } from "@/components/query-state";
import { Alert, Button, Card, CardBody, CardFooter, Field, Input } from "@/components/ui";
import { useSubmit } from "@/components/use-submit";
import { useScreenTab } from "@/components/workspace/workspace";
import { quotesApi, type SalesQuote } from "@/lib/api/sales/quotes";
import { type SalesOrder, sellingApi } from "@/lib/api/sales/selling";
import { today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { ChoiceSelect, useChoices } from "./pickers";
import { SaleLines, useSaleLines } from "./sale-lines";
import { paths } from "./shared";

const blank = () => ({
  customerCode: "",
  orderDate: today(),
  expectedDate: "",
  warehouseCode: "",
  reference: "",
  notes: "",
});

const draftOf = (o: SalesOrder): ReturnType<typeof blank> => ({
  customerCode: o.customerCode,
  orderDate: o.orderDate,
  expectedDate: o.expectedDate ?? "",
  warehouseCode: o.warehouseCode ?? "",
  reference: o.reference ?? "",
  notes: o.notes ?? "",
});
const orderOf = (q: SalesQuote): ReturnType<typeof blank> => ({
  ...blank(),
  customerCode: q.customerCode ?? "",
  reference: q.reference ?? "",
  notes: q.notes ?? "",
});

export default function NewOrderScreen() {
  return <OrderForm />;
}

export function CorrectOrderScreen() {
  const id = useScreenTab().params.id ?? "";
  const order = useQuery({ queryKey: ["sales", "order", id], queryFn: () => sellingApi.order(id) });
  return <QueryState query={order}>{(o) => <OrderForm correcting={o} />}</QueryState>;
}

/** The customer accepted: an order with what was quoted. */
export function OrderFromQuoteScreen() {
  const id = useScreenTab().params.id ?? "";
  const quote = useQuery({ queryKey: ["sales", "quote", id], queryFn: () => quotesApi.one(id) });
  return <QueryState query={quote}>{(q) => <OrderForm quote={q} />}</QueryState>;
}

function OrderForm({ correcting, quote }: { correcting?: SalesOrder; quote?: SalesQuote }) {
  const [order, setOrder] = useState(() =>
    correcting ? draftOf(correcting) : quote ? orderOf(quote) : blank(),
  );
  const lines = useSaleLines({
    saved: (correcting ?? quote)?.lines,
    quoted: Boolean(quote ?? correcting?.quoteId),
    customerCode: order.customerCode,
    date: order.orderDate,
  });
  const { busy, problem, run } = useSubmit();
  const form = useDocumentForm(correcting);
  const { setUnsaved, close } = useScreenTab();
  const quoteNumber = quote?.number ?? correcting?.quoteNumber;
  const customers = useChoices().data?.customers;
  const set = (patch: Partial<typeof order>) => setOrder((o) => ({ ...o, ...patch }));
  const save = run(async () => {
    const request = {
      ...order,
      expectedDate: order.expectedDate || null,
      warehouseCode: (lines.hasStock && order.warehouseCode) || null,
      reference: order.reference || null,
      notes: order.notes || null,
      lines: lines.request(),
      withOffers: lines.withOffers,
      quoteId: quote?.id ?? null,
    };
    const saved = await (correcting
      ? sellingApi.correctOrder(correcting.id, request)
      : sellingApi.createOrder(request));
    setOrder(blank());
    lines.reset();
    if (quote) close(); // it is ordered now
    form.done(saved, {
      path: `${paths.orders}/${saved.id}`,
      queryKey: ["sales", "order", saved.id],
      refresh: [["sales"]],
      said: msg("approval.approved", { name: saved.number }),
    });
  });

  return (
    <>
      {form.header(msg("so.new"), msg("so.new.intro"))}
      <Card>
        <form onSubmit={save}>
          <CardBody className="space-y-6">
            {quote && (
              <Alert title={msg("quote.orderFrom", { number: quote.number })}>
                {msg(quote.customerCode ? "quote.orderFromBody" : "quote.orderFromNew", {
                  name: quote.customerName,
                })}
              </Alert>
            )}
            <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-[2fr_1fr_1fr]">
              <Field label={msg("ar.party")} required>
                {quoteNumber && order.customerCode && (correcting || quote?.customerCode) ? (
                  <Input value={quote?.customerName ?? correcting?.customerName} readOnly />
                ) : (
                  <ChoiceSelect
                    of="customers"
                    value={order.customerCode}
                    onChange={(customerCode) => set({ customerCode })}
                  />
                )}
              </Field>
              <Field label={msg("order.date")} required>
                <Input
                  type="date"
                  value={order.orderDate}
                  onChange={(e) => set({ orderDate: e.target.value })}
                />
              </Field>
              <Field label={msg("so.expected")}>
                <Input
                  type="date"
                  min={order.orderDate}
                  value={order.expectedDate}
                  onChange={(e) => set({ expectedDate: e.target.value })}
                />
              </Field>
              {lines.hasStock && (
                <>
                  <Field label={msg("so.deliverFrom")} required>
                    <ChoiceSelect
                      of="warehouses"
                      value={order.warehouseCode}
                      onChange={(warehouseCode) => set({ warehouseCode })}
                    />
                  </Field>
                  <Field label={msg("so.itemAccount")} required className="lg:col-span-2">
                    <ChoiceSelect
                      of="incomeAccounts"
                      value={lines.itemAccountCode}
                      onChange={lines.setItemAccountCode}
                    />
                  </Field>
                </>
              )}
              <Field label={msg("ledger.journal.reference")} hint={msg("so.referenceHint")}>
                <Input
                  value={order.reference}
                  maxLength={50}
                  onChange={(e) => set({ reference: e.target.value })}
                />
              </Field>
              <Field label={msg("doc.notes")} className="lg:col-span-2">
                <Input value={order.notes} maxLength={500} onChange={(e) => set({ notes: e.target.value })} />
              </Field>
            </div>
            <SaleLines
              of={lines}
              onChange={() => setUnsaved(true)}
              currency={customers?.find((s) => s.code === order.customerCode)?.currencyCode}
            />
            <ProblemMessage problem={problem} />
          </CardBody>
          <CardFooter>
            <Button type="submit" loading={busy}>
              {form.submitLabel(msg("order.save"))}
            </Button>
          </CardFooter>
        </form>
      </Card>
    </>
  );
}
