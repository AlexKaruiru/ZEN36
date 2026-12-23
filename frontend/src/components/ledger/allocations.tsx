"use client";

import { AmountInput, Button, Field } from "@/components/ui";
import { formatDate, formatMoney, parseAmount } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";

/** An unpaid invoice or bill. */
export interface OpenDocument {
  id: string;
  number: string;
  description: string;
  dueDate: string;
  outstanding: number;
}

/** Text typed per document id. */
export type Allocations = Record<string, string>;

const cents = (value: number) => Math.round(value * 100);
export const allocated = (all: Allocations) =>
  Object.values(all).reduce((sum, text) => sum + cents(parseAmount(text) || 0), 0) / 100;

/** Pays the ones due longest first, until the money is used up. */
export function oldestFirst(amount: number, documents: OpenDocument[]): Allocations {
  let left = cents(amount);
  const result: Allocations = {};
  for (const d of [...documents].sort((a, b) => a.dueDate.localeCompare(b.dueDate))) {
    const part = Math.min(left, cents(d.outstanding));
    if (part <= 0) continue;
    result[d.id] = (part / 100).toFixed(2);
    left -= part;
  }
  return result;
}

interface AllocationTableProps {
  documents: OpenDocument[];
  /** The money received or paid. */
  amount: number;
  value: Allocations;
  onChange: (value: Allocations) => void;
  /** What happens to money not used: "stays as credit...". */
  restNote: string;
}

/** Which invoices (or bills) a receipt (or payment) settles, and with how much. */
export function AllocationTable({ documents, amount, value, onChange, restNote }: AllocationTableProps) {
  const rest = (cents(amount) - cents(allocated(value))) / 100;
  return (
    <div className="space-y-3">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <p className="font-medium text-sm">{msg("alloc.title")}</p>
        <Button
          variant="soft"
          size="sm"
          disabled={!(amount > 0)}
          onClick={() => onChange(oldestFirst(amount, documents))}
        >
          {msg("alloc.oldestFirst")}
        </Button>
      </div>
      <ul className="divide-y divide-line rounded-md border border-line">
        {documents.map((d) => (
          <li key={d.id} className="grid grid-cols-[1fr_9rem] items-center gap-3 px-3 py-2 text-sm">
            <div className="min-w-0">
              <p className="truncate">
                <span className="font-medium">{d.number}</span> {d.description}
              </p>
              <p className="text-muted">
                {msg("alloc.due", { date: formatDate(d.dueDate), amount: formatMoney(d.outstanding) })}
              </p>
            </div>
            <Field label={msg("alloc.amountFor", { number: d.number })} hideLabel>
              <AmountInput
                value={value[d.id] ?? ""}
                placeholder="0.00"
                onChange={(e) => onChange({ ...value, [d.id]: e.target.value })}
              />
            </Field>
          </li>
        ))}
      </ul>
      {amount > 0 && rest !== 0 && (
        <p className={rest < 0 ? "text-danger text-sm" : "text-muted text-sm"} role="status">
          {rest < 0
            ? msg("alloc.tooMuch", { amount: formatMoney(-rest) })
            : `${formatMoney(rest)} ${restNote}`}
        </p>
      )}
    </div>
  );
}
