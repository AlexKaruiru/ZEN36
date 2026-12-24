"use client";

import { Plus } from "lucide-react";
import { useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { RemoveLine } from "@/components/line-buttons";
import { AmountInput, Button, Field, Input, Select } from "@/components/ui";
import type { PaymentMethod, Sale } from "@/lib/api/pos/pos";
import { formatMoney, parseAmount } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { likelyNotes, type Payment, settle } from "./basket";

export interface Paid {
  customerName: string | null;
  payments: { methodCode: string; amount: number; reference: string | null }[];
}

/** How the customer pays: one way, or split over several. */
export function PayDialog({
  total,
  methods,
  sell,
  onClose,
  onDone,
}: {
  total: number;
  /** The active ones. */
  methods: PaymentMethod[];
  sell: (paid: Paid) => Promise<Sale>;
  onClose: () => void;
  onDone: (sale: Sale) => void;
}) {
  const first = methods.find((m) => m.kind === "Cash") ?? methods[0];
  const [payments, setPayments] = useState<Payment[]>([
    { methodCode: first?.code ?? "", amount: total.toFixed(2), reference: "" },
  ]);
  const [customer, setCustomer] = useState("");
  const kindOf = (code: string) => methods.find((m) => m.code === code)?.kind;
  const amounts = payments.map((p) => ({ kind: kindOf(p.methodCode), amount: parseAmount(p.amount) }));
  const { change, missing, changeWithoutCash } = settle(total, amounts);
  const set = (index: number, part: Partial<Payment>) =>
    setPayments(payments.map((p, i) => (i === index ? { ...p, ...part } : p)));
  const add = () => {
    const next = methods.find((m) => payments.every((p) => p.methodCode !== m.code)) ?? first;
    setPayments([...payments, { methodCode: next?.code ?? "", amount: missing.toFixed(2), reference: "" }]);
  };
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("pay.title", { amount: formatMoney(total) })}
      submitLabel={msg("pay.finish")}
      disabled={missing > 0 || changeWithoutCash || amounts.some((a) => !(a.amount > 0))}
      action={() =>
        sell({
          customerName: customer.trim() || null,
          payments: payments.map((p) => ({
            methodCode: p.methodCode,
            amount: parseAmount(p.amount),
            reference: p.reference.trim() || null,
          })),
        })
      }
      onDone={onDone}
    >
      {payments.map((p, i) => {
        const isCash = kindOf(p.methodCode) === "Cash";
        return (
          // biome-ignore lint/suspicious/noArrayIndexKey: a payment has nothing else that tells it apart
          <fieldset key={i} className="space-y-3">
            <legend className="sr-only">{msg("pay.payment", { line: i + 1 })}</legend>
            <div className="flex items-end gap-2">
              <Field label={msg("pay.method")} required className="flex-1">
                <Select value={p.methodCode} onChange={(e) => set(i, { methodCode: e.target.value })}>
                  {methods.map((m) => (
                    <option key={m.code} value={m.code}>
                      {m.name}
                    </option>
                  ))}
                </Select>
              </Field>
              <Field label={msg(isCash ? "pay.received" : "pay.amount")} required className="flex-1">
                <AmountInput value={p.amount} onChange={(e) => set(i, { amount: e.target.value })} />
              </Field>
              {payments.length > 1 && (
                <RemoveLine
                  line={i + 1}
                  disabled={false}
                  onClick={() => setPayments(payments.filter((_, other) => other !== i))}
                />
              )}
            </div>
            {isCash && payments.length === 1 && (
              <div className="flex flex-wrap gap-2">
                {[total, ...likelyNotes(total)].map((n) => (
                  <Button
                    key={n}
                    variant="secondary"
                    size="sm"
                    onClick={() => set(i, { amount: n.toFixed(2) })}
                  >
                    {n === total ? msg("pay.exact") : formatMoney(n)}
                  </Button>
                ))}
              </div>
            )}
            {!isCash && (
              <Field label={msg("pay.reference")} hint={msg("pay.referenceHint")}>
                <Input
                  value={p.reference}
                  maxLength={100}
                  onChange={(e) => set(i, { reference: e.target.value })}
                />
              </Field>
            )}
          </fieldset>
        );
      })}
      {missing > 0 && (
        <Button variant="soft" size="sm" onClick={add}>
          <Plus aria-hidden />
          {msg("pay.add")}
        </Button>
      )}
      <p
        aria-live="polite"
        className="flex justify-between rounded-md bg-subtle px-4 py-3 font-semibold text-lg tabular-nums"
      >
        <span>{msg(missing > 0 ? "pay.missing" : "sale.change")}</span>
        <span>{formatMoney(missing > 0 ? missing : change)}</span>
      </p>
      {changeWithoutCash && <p className="text-danger text-sm">{msg("pay.changeWithoutCash")}</p>}
      <Field label={msg("sale.customer")}>
        <Input value={customer} maxLength={100} onChange={(e) => setCustomer(e.target.value)} />
      </Field>
    </ActionDialog>
  );
}
