"use client";

import { type QueryKey, useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { QuantityLines } from "@/components/orders/quantity-lines";
import { ProblemMessage } from "@/components/problem-message";
import {
  Button,
  Card,
  CardBody,
  CardFooter,
  Checkbox,
  EmptyState,
  Field,
  Input,
  Select,
} from "@/components/ui";
import { useSubmit } from "@/components/use-submit";
import { useScreenTab, useWorkspace } from "@/components/workspace/workspace";
import { formatNumber, parseAmount, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";

interface CountedLine {
  orderLineNo: number;
  quantity: number;
}

export interface EarlierReturn {
  status: string;
  /** The delivery or goods receipt it was for. */
  movementId: string;
  invoiceId: string | null;
  lines: CountedLine[];
}

/** The delivery or goods receipt that goods come back from, with all that says how much still can. */
export interface Returnable {
  id: string;
  number: string;
  date: string;
  lines: (CountedLine & { description: string; itemCode: string | null })[];
  invoices: { id: string; label: string; lines: CountedLine[] }[];
  earlier: EarlierReturn[];
  /** By order line: moved, but neither invoiced nor returned. */
  uninvoiced: ReadonlyMap<number, number>;
}

const ofLine = (lines: CountedLine[], lineNo: number) =>
  lines.filter((l) => l.orderLineNo === lineNo).reduce((sum, l) => sum + l.quantity, 0);

/** What can still come back of a line: of this delivery or receipt, and of the invoice (or of what is not invoiced yet). */
export function canComeBack(from: Returnable, invoiceId: string | null, lineNo: number): number {
  const taken = (which: (r: EarlierReturn) => boolean) =>
    ofLine(
      from.earlier.filter((r) => r.status !== "Rejected" && which(r)).flatMap((r) => r.lines),
      lineNo,
    );
  const billed = invoiceId
    ? ofLine(from.invoices.find((i) => i.id === invoiceId)?.lines ?? [], lineNo) -
      taken((r) => r.invoiceId === invoiceId)
    : (from.uninvoiced.get(lineNo) ?? 0);
  const moved = ofLine(from.lines, lineNo) - taken((r) => r.movementId === from.id);
  return Math.max(0, Math.min(moved, billed));
}

export interface EnteredReturn {
  invoiceId: string | null;
  date: string;
  reason: string;
  lines: { lineNo: number; quantity: number; toStock: boolean }[];
}

interface ReturnEntryProps {
  from: Returnable;
  /** Above the choice of invoice: "Credit on invoice". */
  invoiceLabel: string;
  dateLabel: string;
  reasonHint: string;
  /** Above the full quantity: "Delivered". */
  movedLabel: string;
  /** When given, each stock item asks whether it goes back into stock. */
  goodAgain?: (quantity: string) => string;
  refresh: QueryKey[];
  /** Saves it and gives the address of what was made. */
  save: (entered: EnteredReturn) => Promise<string>;
}

const uninvoiced = "none";

/** Goods of one delivery (from a customer) or goods receipt (to a supplier) that come or go back. */
export function ReturnEntry({ from, goodAgain, ...props }: ReturnEntryProps) {
  const { setUnsaved, close } = useScreenTab();
  const { open } = useWorkspace();
  const queries = useQueryClient();
  const { busy, problem, run } = useSubmit();
  const [date, setDate] = useState(today);
  const [reason, setReason] = useState("");
  const [typed, setTyped] = useState<Record<number, string>>({});
  const [spoiled, setSpoiled] = useState<Record<number, boolean>>({});
  const [picked, setPicked] = useState("");

  const linesOf = (invoiceId: string | null) =>
    from.lines.filter((l) => canComeBack(from, invoiceId, l.orderLineNo) > 0);
  const choices = [
    ...from.invoices.filter((i) => linesOf(i.id).length > 0).map((i) => ({ value: i.id, label: i.label })),
    ...(linesOf(null).length > 0 ? [{ value: uninvoiced, label: msg("return.notInvoiced") }] : []),
  ];
  const choice = choices.some((c) => c.value === picked) ? picked : (choices[0]?.value ?? "");
  if (!choice) return <EmptyState title={msg("return.nothing", { number: from.number })} />;

  const invoiceId = choice === uninvoiced ? null : choice;
  const lines = linesOf(invoiceId);
  const amount = (lineNo: number) => parseAmount(typed[lineNo] ?? "");
  const entered = lines
    .map((l) => ({
      lineNo: l.orderLineNo,
      quantity: amount(l.orderLineNo),
      toStock: l.itemCode !== null && !spoiled[l.orderLineNo],
    }))
    .filter((l) => l.quantity > 0);

  const submit = run(async () => {
    const address = await props.save({ invoiceId, date, reason, lines: entered });
    for (const queryKey of props.refresh) queries.invalidateQueries({ queryKey });
    setUnsaved(false);
    close();
    open(address);
  });

  return (
    <Card>
      <form onSubmit={submit}>
        <CardBody className="space-y-6">
          <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-[2fr_1fr_2fr]">
            <Field label={props.invoiceLabel} required>
              <Select value={choice} onChange={(e) => setPicked(e.target.value)}>
                {choices.map((c) => (
                  <option key={c.value} value={c.value}>
                    {c.label}
                  </option>
                ))}
              </Select>
            </Field>
            <Field label={props.dateLabel} required>
              <Input type="date" min={from.date} value={date} onChange={(e) => setDate(e.target.value)} />
            </Field>
            <Field label={msg("note.why")} hint={props.reasonHint} required>
              <Input
                value={reason}
                maxLength={200}
                onChange={(e) => {
                  setReason(e.target.value);
                  setUnsaved(true);
                }}
              />
            </Field>
          </div>
          <QuantityLines
            lines={lines.map((l) => ({
              lineNo: l.orderLineNo,
              name: l.description,
              ordered: l.quantity,
              open: canComeBack(from, invoiceId, l.orderLineNo),
              below: goodAgain && l.itemCode && amount(l.orderLineNo) > 0 && (
                <Checkbox
                  label={goodAgain(formatNumber(amount(l.orderLineNo)))}
                  checked={!spoiled[l.orderLineNo]}
                  onCheckedChange={(on) => setSpoiled({ ...spoiled, [l.orderLineNo]: on !== true })}
                />
              ),
            }))}
            value={typed}
            onChange={(next) => {
              setTyped(next);
              setUnsaved(true);
            }}
            orderedLabel={props.movedLabel}
            openLabel={msg("return.open")}
            label={msg("return.now")}
          />
          <ProblemMessage problem={problem} />
        </CardBody>
        <CardFooter>
          <Button type="submit" loading={busy} disabled={entered.length === 0 || reason.trim() === ""}>
            {msg("return.save")}
          </Button>
        </CardFooter>
      </form>
    </Card>
  );
}
