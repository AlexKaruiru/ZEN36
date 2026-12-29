"use client";

import { useQuery } from "@tanstack/react-query";
import { useState } from "react";
import { ChoiceSelect } from "@/components/choice-select";
import { useDocumentForm } from "@/components/documents/correct";
import { ItemOrAccountPicker, splitTarget, targetOf } from "@/components/inventory/pickers";
import { DocumentLines, draftLines, emptyLine } from "@/components/ledger/document-lines";
import { ProblemMessage } from "@/components/problem-message";
import { QueryState } from "@/components/query-state";
import { Button, Card, CardBody, CardFooter, Field, Input } from "@/components/ui";
import { useSubmit } from "@/components/use-submit";
import { useScreenTab } from "@/components/workspace/workspace";
import { type PurchaseOrder, purchasingApi } from "@/lib/api/procurement/purchasing";
import { parseAmount, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { useChoices } from "./pickers";
import { paths } from "./shared";

const blank = () => ({
  supplierCode: "",
  orderDate: today(),
  expectedDate: "",
  warehouseCode: "",
  reference: "",
  notes: "",
});

const draftOf = (o: PurchaseOrder): ReturnType<typeof blank> => ({
  supplierCode: o.supplierCode,
  orderDate: o.orderDate,
  expectedDate: o.expectedDate ?? "",
  warehouseCode: o.warehouseCode ?? "",
  reference: o.reference ?? "",
  notes: o.notes ?? "",
});
const linesOf = (o: PurchaseOrder) => draftLines(o.lines, (l) => targetOf(l.itemCode, l.expenseAccountCode));

export default function NewOrderScreen() {
  return <OrderForm />;
}

export function CorrectOrderScreen() {
  const id = useScreenTab().params.id ?? "";
  const order = useQuery({ queryKey: ["proc", "order", id], queryFn: () => purchasingApi.order(id) });
  return <QueryState query={order}>{(o) => <OrderForm correcting={o} />}</QueryState>;
}

function OrderForm({ correcting }: { correcting?: PurchaseOrder }) {
  const [order, setOrder] = useState(() => (correcting ? draftOf(correcting) : blank()));
  const [lines, setLines] = useState(() => (correcting ? linesOf(correcting) : [emptyLine()]));
  const { busy, problem, run } = useSubmit();
  const form = useDocumentForm(correcting);
  const { setUnsaved } = useScreenTab();
  const { data: choices } = useChoices();
  const itemName = (target: string) =>
    choices?.items.find((i) => i.code === splitTarget(target).itemCode)?.name ?? "";
  const set = (patch: Partial<typeof order>) => setOrder((o) => ({ ...o, ...patch }));
  const hasStock = lines.some((l) => splitTarget(l.accountCode).itemCode);

  const save = run(async () => {
    const request = {
      ...order,
      expectedDate: order.expectedDate || null,
      warehouseCode: (hasStock && order.warehouseCode) || null,
      reference: order.reference || null,
      notes: order.notes || null,
      lines: lines.map((l) => {
        const { itemCode, accountCode } = splitTarget(l.accountCode);
        return {
          itemCode,
          expenseAccountCode: accountCode,
          description: l.description,
          quantity: parseAmount(l.quantity),
          unitPrice: parseAmount(l.unitPrice),
          taxCode: l.taxCode || null,
        };
      }),
    };
    const saved = await (correcting
      ? purchasingApi.correctOrder(correcting.id, request)
      : purchasingApi.createOrder(request));
    setOrder(blank());
    setLines([emptyLine()]);
    form.done(saved, {
      path: `${paths.orders}/${saved.id}`,
      queryKey: ["proc", "order", saved.id],
      refresh: [["proc"]],
      said: msg("approval.approved", { name: saved.number }),
    });
  });

  return (
    <>
      {form.header(msg("po.new"), msg("po.new.intro"))}
      <Card>
        <form onSubmit={save}>
          <CardBody className="space-y-6">
            <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-[2fr_1fr_1fr]">
              <Field label={msg("ap.party")} required>
                <ChoiceSelect
                  options={choices?.suppliers.filter((s) => s.isActive)}
                  placeholder={msg("ap.pickParty")}
                  value={order.supplierCode}
                  onChange={(supplierCode) => set({ supplierCode })}
                />
              </Field>
              <Field label={msg("order.date")} required>
                <Input
                  type="date"
                  value={order.orderDate}
                  onChange={(e) => set({ orderDate: e.target.value })}
                />
              </Field>
              <Field label={msg("po.expected")}>
                <Input
                  type="date"
                  min={order.orderDate}
                  value={order.expectedDate}
                  onChange={(e) => set({ expectedDate: e.target.value })}
                />
              </Field>
              {hasStock && (
                <Field label={msg("po.receiveInto")} required>
                  <ChoiceSelect
                    options={choices?.warehouses.filter((w) => w.isActive)}
                    placeholder={msg("stock.pickWarehouse")}
                    value={order.warehouseCode}
                    onChange={(warehouseCode) => set({ warehouseCode })}
                  />
                </Field>
              )}
              <Field label={msg("ledger.journal.reference")} hint={msg("po.referenceHint")}>
                <Input
                  value={order.reference}
                  maxLength={50}
                  onChange={(e) => set({ reference: e.target.value })}
                />
              </Field>
              <Field label={msg("doc.notes")} className={hasStock ? undefined : "lg:col-span-2"}>
                <Input value={order.notes} maxLength={500} onChange={(e) => set({ notes: e.target.value })} />
              </Field>
            </div>
            <DocumentLines
              lines={lines}
              onChange={(next) => {
                setLines(next);
                setUnsaved(true);
              }}
              tax="input"
              taxCodes={choices?.taxCodes ?? []}
              currency={choices?.suppliers.find((s) => s.code === order.supplierCode)?.currencyCode}
              target={{
                label: msg("stock.itemOrAccount"),
                render: (line, change) => (
                  <ItemOrAccountPicker
                    items={choices?.items}
                    accounts={choices?.accounts ?? []}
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
