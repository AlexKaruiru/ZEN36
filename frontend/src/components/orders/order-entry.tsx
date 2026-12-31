"use client";

import { type QueryKey, type UseQueryResult, useQueryClient } from "@tanstack/react-query";
import { type ReactNode, useState } from "react";
import { type QuantityLine, QuantityLines } from "@/components/orders/quantity-lines";
import { ProblemMessage } from "@/components/problem-message";
import { QueryState } from "@/components/query-state";
import { Button, Card, CardBody, CardFooter, Combobox, Field, PageHeader } from "@/components/ui";
import { useSubmit } from "@/components/use-submit";
import { useScreenTab, useWorkspace } from "@/components/workspace/workspace";
import { parseAmount } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";

/** What a purchase order and a sales order have in common. */
interface Order {
  id: string;
  number: string;
  lines: { lineNo: number; description: string; quantity: number; unitPrice: number }[];
}
/** Lines of the order with how much of each is entered now; those left at nothing are not in it. */
type Entered<O extends Order> = { line: O["lines"][number]; quantity: number }[];

interface OrderEntryProps<O extends Order> {
  title: string;
  intro: string;
  orders: UseQueryResult<O[]>;
  /** "Purchase order" or "Sales order". */
  orderLabel: string;
  partyName: (order: O) => string;
  /** Only orders of which something can still be entered. */
  eligible: (order: O) => boolean;
  /** How much of a line can still be entered. */
  openOf: (line: O["lines"][number]) => number;
  openLabel: string;
  quantityLabel: string;
  withPrices?: boolean;
  /** A remark under the name of a line. */
  note?: (line: O["lines"][number], order: O) => string | undefined;
  /** More about a line of which something is entered, under it. */
  below?: (line: O["lines"][number], order: O, quantity: number) => ReactNode;
  submitLabel: string;
  /** The other fields; those that depend on the order get it once it is chosen. */
  children: ReactNode | ((order?: O) => ReactNode);
  footer?: (entered: Entered<O>, order: O) => ReactNode;
  /** Saves and gives the address of what was made. */
  save: (order: O, entered: Entered<O>) => Promise<string>;
  /** What is loaded again after saving. */
  refresh: QueryKey[];
}

/** A form for a part of an order: goods received, delivered or invoiced. The order comes from the address or is chosen. */
export function OrderEntry<O extends Order>({ orders, eligible, ...props }: OrderEntryProps<O>) {
  return (
    <>
      <PageHeader title={props.title} description={props.intro} />
      <QueryState query={orders}>
        {(all) => <EntryForm {...props} orders={all.filter(eligible)} />}
      </QueryState>
    </>
  );
}

function EntryForm<O extends Order>({
  orders,
  openOf,
  save,
  children,
  ...props
}: Omit<OrderEntryProps<O>, "orders" | "eligible"> & { orders: O[] }) {
  const { params, setUnsaved } = useScreenTab();
  const { open } = useWorkspace();
  const queries = useQueryClient();
  const { busy, problem, run } = useSubmit();
  const [orderId, setOrderId] = useState(params.id ?? "");
  const [typed, setTyped] = useState<Record<number, string>>({});
  const order = orders.find((o) => o.id === orderId);

  const lines: O["lines"][number][] = order?.lines.filter((l) => openOf(l) > 0) ?? [];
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
    for (const queryKey of props.refresh) queries.invalidateQueries({ queryKey });
    open(address);
  });

  return (
    <Card>
      <form onSubmit={submit}>
        <CardBody className="space-y-6">
          <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-[2fr_1fr_1fr]">
            <Field label={props.orderLabel} required>
              <Combobox
                options={orders.map((o) => ({ value: o.id, label: `${o.number} ${props.partyName(o)}` }))}
                placeholder={msg(orders.length === 0 ? "order.noneToPick" : "order.pick")}
                value={orderId}
                onChange={(id) => {
                  setOrderId(id);
                  setTyped({});
                }}
              />
            </Field>
            {typeof children === "function" ? children(order) : children}
          </div>
          {order && (
            <QuantityLines
              lines={lines.map(
                (l): QuantityLine => ({
                  lineNo: l.lineNo,
                  name: l.description,
                  note: props.note?.(l, order),
                  ordered: l.quantity,
                  open: openOf(l),
                  unitPrice: props.withPrices ? l.unitPrice : undefined,
                  below: entered
                    .filter((e) => e.line === l)
                    .map((e) => props.below?.(l, order, e.quantity))[0],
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
