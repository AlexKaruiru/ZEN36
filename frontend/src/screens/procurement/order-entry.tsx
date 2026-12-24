"use client";

import { useQueryClient } from "@tanstack/react-query";
import { type ReactNode, useState } from "react";
import { type QuantityLine, QuantityLines } from "@/components/orders/quantity-lines";
import { ProblemMessage } from "@/components/problem-message";
import { QueryState } from "@/components/query-state";
import { Button, Card, CardBody, CardFooter, Combobox, Field, PageHeader } from "@/components/ui";
import { useSubmit } from "@/components/use-submit";
import { useScreenTab, useWorkspace } from "@/components/workspace/workspace";
import type { PurchaseOrder } from "@/lib/api/procurement/purchasing";
import { parseAmount } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { useOrders } from "./shared";

type Line = PurchaseOrder["lines"][number];
/** Lines of the order with how much of each is entered now; those left at nothing are not in it. */
export type Entered = { line: Line; quantity: number }[];

interface OrderEntryProps {
  title: string;
  intro: string;
  /** Only orders of which something can still be entered. */
  eligible: (order: PurchaseOrder) => boolean;
  openOnly?: boolean;
  /** How much of a line can still be entered. */
  openOf: (line: Line) => number;
  openLabel: string;
  quantityLabel: string;
  withPrices?: boolean;
  submitLabel: string;
  /** The other fields. */
  children: ReactNode;
  footer?: (entered: Entered, order: PurchaseOrder) => ReactNode;
  /** Saves and gives the address of what was made. */
  save: (order: PurchaseOrder, entered: Entered) => Promise<string>;
}

/** A form for a part of an order: goods received or a supplier's invoice. The order comes from the address or is chosen. */
export function OrderEntry(props: OrderEntryProps) {
  const orders = useOrders(props.openOnly);
  return (
    <>
      <PageHeader title={props.title} description={props.intro} />
      <QueryState query={orders}>
        {(all) => <EntryForm {...props} orders={all.filter(props.eligible)} />}
      </QueryState>
    </>
  );
}

function EntryForm({
  orders,
  openOf,
  save,
  children,
  ...props
}: OrderEntryProps & { orders: PurchaseOrder[] }) {
  const { params, setUnsaved } = useScreenTab();
  const { open } = useWorkspace();
  const queries = useQueryClient();
  const { busy, problem, run } = useSubmit();
  const [orderId, setOrderId] = useState(params.id ?? "");
  const [typed, setTyped] = useState<Record<number, string>>({});
  const order = orders.find((o) => o.id === orderId);

  const lines = order?.lines.filter((l) => openOf(l) > 0) ?? [];
  // Mostly everything that is left comes at once.
  const value = Object.fromEntries(lines.map((l) => [l.lineNo, typed[l.lineNo] ?? String(openOf(l))]));
  const entered = lines
    .map((line) => ({ line, quantity: parseAmount(value[line.lineNo] ?? "") }))
    .filter((e) => e.quantity > 0);

  const submit = run(async () => {
    if (!order) return;
    const address = await save(order, entered);
    setOrderId("");
    setTyped({});
    setUnsaved(false);
    queries.invalidateQueries({ queryKey: ["proc"] });
    open(address);
  });

  return (
    <Card>
      <form onSubmit={submit}>
        <CardBody className="space-y-6">
          <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-[2fr_1fr_1fr]">
            <Field label={msg("po.one")} required>
              <Combobox
                options={orders.map((o) => ({ value: o.id, label: `${o.number} ${o.supplierName}` }))}
                placeholder={msg(orders.length === 0 ? "po.noneToPick" : "po.pick")}
                value={orderId}
                onChange={(id) => {
                  setOrderId(id);
                  setTyped({});
                }}
              />
            </Field>
            {children}
          </div>
          {order && (
            <QuantityLines
              lines={lines.map(
                (l): QuantityLine => ({
                  lineNo: l.lineNo,
                  name: l.description,
                  ordered: l.quantity,
                  open: openOf(l),
                  unitPrice: props.withPrices ? l.unitPrice : undefined,
                }),
              )}
              value={value}
              onChange={(next) => {
                setTyped(next);
                setUnsaved(true);
              }}
              openLabel={props.openLabel}
              label={props.quantityLabel}
            />
          )}
          {order && props.footer?.(entered, order)}
          <ProblemMessage problem={problem} />
        </CardBody>
        <CardFooter>
          <Button type="submit" loading={busy} disabled={entered.length === 0}>
            {props.submitLabel}
          </Button>
        </CardFooter>
      </form>
    </Card>
  );
}
