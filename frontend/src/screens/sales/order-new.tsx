"use client";

import { useQuery } from "@tanstack/react-query";
import { useState } from "react";
import { useDocumentForm } from "@/components/documents/correct";
import {
  ItemOrAccountSelect,
  StockAccountSelect,
  splitTarget,
  targetOf,
  useItems,
  WarehouseSelect,
} from "@/components/inventory/pickers";
import { DocumentLines, draftLines, emptyLine } from "@/components/ledger/document-lines";
import { PartySelect, receivables, useParties } from "@/components/ledger/trade";
import { ProblemMessage } from "@/components/problem-message";
import { QueryState } from "@/components/query-state";
import { Button, Card, CardBody, CardFooter, Field, Input } from "@/components/ui";
import { useSubmit } from "@/components/use-submit";
import { useScreenTab } from "@/components/workspace/workspace";
import { type SalesOrder, sellingApi } from "@/lib/api/sales/selling";
import { parseAmount, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { paths } from "./shared";

const blank = () => ({
  customerCode: "",
  orderDate: today(),
  expectedDate: "",
  warehouseCode: "",
  itemAccountCode: "",
  reference: "",
  notes: "",
});

/** The form has one income account for all stock lines. */
const itemAccountOf = (o: SalesOrder) => o.lines.find((l) => l.itemCode)?.incomeAccountCode ?? "";
const draftOf = (o: SalesOrder): ReturnType<typeof blank> => ({
  customerCode: o.customerCode,
  orderDate: o.orderDate,
  expectedDate: o.expectedDate ?? "",
  warehouseCode: o.warehouseCode ?? "",
  itemAccountCode: itemAccountOf(o),
  reference: o.reference ?? "",
  notes: o.notes ?? "",
});
const linesOf = (o: SalesOrder) => draftLines(o.lines, (l) => targetOf(l.itemCode, l.incomeAccountCode));

export default function NewOrderScreen() {
  return <OrderForm />;
}

export function CorrectOrderScreen() {
  const id = useScreenTab().params.id ?? "";
  const order = useQuery({ queryKey: ["sales", "order", id], queryFn: () => sellingApi.order(id) });
  return <QueryState query={order}>{(o) => <OrderForm correcting={o} />}</QueryState>;
}

function OrderForm({ correcting }: { correcting?: SalesOrder }) {
  const [order, setOrder] = useState(() => (correcting ? draftOf(correcting) : blank()));
  const [lines, setLines] = useState(() => (correcting ? linesOf(correcting) : [emptyLine()]));
  const { busy, problem, run } = useSubmit();
  const form = useDocumentForm(correcting);
  const { setUnsaved } = useScreenTab();
  const { data: customers = [] } = useParties(receivables);
  const { data: items = [] } = useItems();
  const itemName = (target: string) => items.find((i) => i.code === splitTarget(target).itemCode)?.name ?? "";
  const set = (patch: Partial<typeof order>) => setOrder((o) => ({ ...o, ...patch }));
  const hasStock = lines.some((l) => splitTarget(l.accountCode).itemCode);

  /** An order made otherwise can have one per item: those stay, unless another one is chosen here. */
  const itemAccount = (itemCode: string) =>
    (correcting &&
      order.itemAccountCode === itemAccountOf(correcting) &&
      correcting.lines.find((l) => l.itemCode === itemCode)?.incomeAccountCode) ||
    order.itemAccountCode;

  const save = run(async () => {
    const { itemAccountCode: _, ...details } = order;
    const request = {
      ...details,
      expectedDate: order.expectedDate || null,
      warehouseCode: (hasStock && order.warehouseCode) || null,
      reference: order.reference || null,
      notes: order.notes || null,
      lines: lines.map((l) => {
        const { itemCode, accountCode } = splitTarget(l.accountCode);
        return {
          itemCode,
          incomeAccountCode: accountCode ?? (itemCode ? itemAccount(itemCode) : ""),
          description: l.description,
          quantity: parseAmount(l.quantity),
          unitPrice: parseAmount(l.unitPrice),
          taxCode: l.taxCode || null,
        };
      }),
    };
    const saved = await (correcting
      ? sellingApi.correctOrder(correcting.id, request)
      : sellingApi.createOrder(request));
    setOrder(blank());
    setLines([emptyLine()]);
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
            <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-[2fr_1fr_1fr]">
              <Field label={msg("ar.party")} required>
                <PartySelect
                  side={receivables}
                  value={order.customerCode}
                  onChange={(customerCode) => set({ customerCode })}
                />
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
              {hasStock && (
                <>
                  <Field label={msg("so.deliverFrom")} required>
                    <WarehouseSelect
                      value={order.warehouseCode}
                      onChange={(warehouseCode) => set({ warehouseCode })}
                    />
                  </Field>
                  <Field label={msg("so.itemAccount")} required className="lg:col-span-2">
                    <StockAccountSelect
                      type={receivables.lineAccounts}
                      value={order.itemAccountCode}
                      onChange={(itemAccountCode) => set({ itemAccountCode })}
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
            <DocumentLines
              lines={lines}
              onChange={(next) => {
                setLines(next);
                setUnsaved(true);
              }}
              tax="output"
              currency={customers.find((s) => s.code === order.customerCode)?.currencyCode}
              target={{
                label: msg("stock.itemOrAccount"),
                render: (line, change) => (
                  <ItemOrAccountSelect
                    accountType={receivables.lineAccounts}
                    value={line.accountCode}
                    onChange={(accountCode) =>
                      change({
                        accountCode,
                        // The item's name, unless the user typed something of their own.
                        ...((!line.description || line.description === itemName(line.accountCode)) && {
                          description: itemName(accountCode),
                        }),
                      })
                    }
                  />
                ),
              }}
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
