"use client";

import { useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { ItemOrAccountSelect, splitTarget, useItems, WarehouseSelect } from "@/components/inventory/pickers";
import { DocumentLines, emptyLine } from "@/components/ledger/document-lines";
import { PartySelect, payables, useParties } from "@/components/ledger/trade";
import { ProblemMessage } from "@/components/problem-message";
import { Button, Card, CardBody, CardFooter, Field, Input, PageHeader, toast } from "@/components/ui";
import { useSubmit } from "@/components/use-submit";
import { useScreenTab, useWorkspace } from "@/components/workspace/workspace";
import { purchasingApi } from "@/lib/api/procurement/purchasing";
import { parseAmount, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { paths } from "./shared";

const blank = () => ({
  supplierCode: "",
  orderDate: today(),
  expectedDate: "",
  warehouseCode: "",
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
  const { data: suppliers = [] } = useParties(payables);
  const { data: items = [] } = useItems();
  const itemName = (target: string) => items.find((i) => i.code === splitTarget(target).itemCode)?.name ?? "";
  const set = (patch: Partial<typeof order>) => setOrder((o) => ({ ...o, ...patch }));
  const hasStock = lines.some((l) => splitTarget(l.accountCode).itemCode);

  const save = run(async () => {
    const saved = await purchasingApi.createOrder({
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
    queries.invalidateQueries({ queryKey: ["proc"] });
    queries.setQueryData(["proc", "order", saved.id], saved); // its tab shows it at once
    open(`${paths.orders}/${saved.id}`);
  });

  return (
    <>
      <PageHeader title={msg("po.new")} description={msg("po.new.intro")} />
      <Card>
        <form onSubmit={save}>
          <CardBody className="space-y-6">
            <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-[2fr_1fr_1fr]">
              <Field label={msg("ap.party")} required>
                <PartySelect
                  side={payables}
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
                  <WarehouseSelect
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
              currency={suppliers.find((s) => s.code === order.supplierCode)?.currencyCode}
              target={{
                label: msg("stock.itemOrAccount"),
                render: (line, change) => (
                  <ItemOrAccountSelect
                    accountType={payables.lineAccounts}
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
