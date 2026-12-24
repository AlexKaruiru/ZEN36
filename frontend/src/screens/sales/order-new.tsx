"use client";

import { useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import {
  ItemOrAccountSelect,
  StockAccountSelect,
  splitTarget,
  useItems,
  WarehouseSelect,
} from "@/components/inventory/pickers";
import { DocumentLines, emptyLine } from "@/components/ledger/document-lines";
import { PartySelect, receivables, useParties } from "@/components/ledger/trade";
import { ProblemMessage } from "@/components/problem-message";
import { Button, Card, CardBody, CardFooter, Field, Input, PageHeader, toast } from "@/components/ui";
import { useSubmit } from "@/components/use-submit";
import { useScreenTab, useWorkspace } from "@/components/workspace/workspace";
import { sellingApi } from "@/lib/api/sales/selling";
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

export default function NewOrderScreen() {
  const [order, setOrder] = useState(blank);
  const [lines, setLines] = useState(() => [emptyLine()]);
  const { busy, problem, run } = useSubmit();
  const { setUnsaved } = useScreenTab();
  const { open } = useWorkspace();
  const queries = useQueryClient();
  const { data: customers = [] } = useParties(receivables);
  const { data: items = [] } = useItems();
  const itemName = (target: string) => items.find((i) => i.code === splitTarget(target).itemCode)?.name ?? "";
  const set = (patch: Partial<typeof order>) => setOrder((o) => ({ ...o, ...patch }));
  const hasStock = lines.some((l) => splitTarget(l.accountCode).itemCode);

  const save = run(async () => {
    const { itemAccountCode, ...details } = order;
    const saved = await sellingApi.createOrder({
      ...details,
      expectedDate: order.expectedDate || null,
      warehouseCode: (hasStock && order.warehouseCode) || null,
      reference: order.reference || null,
      notes: order.notes || null,
      lines: lines.map((l) => {
        const { itemCode, accountCode } = splitTarget(l.accountCode);
        return {
          itemCode,
          incomeAccountCode: accountCode ?? (itemCode ? itemAccountCode : ""),
          description: l.description,
          quantity: parseAmount(l.quantity),
          unitPrice: parseAmount(l.unitPrice),
          taxCode: l.taxCode || null,
        };
      }),
    });
    toast.success(
      msg(saved.status === "Pending" ? "doc.sentForApproval" : "approval.approved", {
        number: saved.number,
        name: saved.number,
      }),
    );
    setOrder(blank());
    setLines([emptyLine()]);
    setUnsaved(false);
    queries.invalidateQueries({ queryKey: ["sales"] });
    queries.setQueryData(["sales", "order", saved.id], saved); // its tab shows it at once
    open(`${paths.orders}/${saved.id}`);
  });

  return (
    <>
      <PageHeader title={msg("so.new")} description={msg("so.new.intro")} />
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
              {msg("order.save")}
            </Button>
          </CardFooter>
        </form>
      </Card>
    </>
  );
}
