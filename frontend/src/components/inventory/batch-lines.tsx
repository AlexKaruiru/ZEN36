"use client";

import { Plus } from "lucide-react";
import { AmountInput, Button, Field, Input } from "@/components/ui";
import { type BatchLine, emptyBatch, together } from "@/lib/batches";
import { formatDate, formatNumber } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { RemoveLine } from "../line-buttons";

interface BatchLinesProps {
  /** The item, for screen readers. */
  name: string;
  value: BatchLine[];
  onChange: (value: BatchLine[]) => void;
  /** What the batches must be together. The one left empty is the rest. */
  total?: number;
  /** Batches the system does not know can be added. */
  canAdd?: boolean;
}

/** The batches of one line of a document, each with its expiry date and how much of it. */
export function BatchLines({ name, value, onChange, total, canAdd = true }: BatchLinesProps) {
  const update = (key: number, patch: Partial<BatchLine>) =>
    onChange(value.map((l) => (l.key === key ? { ...l, ...patch } : l)));
  const sum = together(value);
  const open = value.filter((l) => !l.quantity.trim()).length;
  const rest = total !== undefined && open === 1 ? Number((total - sum).toFixed(4)) : undefined;
  const wrong = total !== undefined && total > 0 && (open === 0 ? sum !== total : sum >= total || open > 1);
  const label = (text: string, i: number) => (
    <>
      {text}
      <span className="sr-only">
        : {name} {i + 1}
      </span>
    </>
  );
  return (
    <div className="rounded-md bg-subtle p-3">
      <ul className="space-y-3">
        {value.map((line, i) => (
          <li
            key={line.key}
            className="grid grid-cols-2 items-end gap-3 sm:grid-cols-[1fr_10rem_9rem_2.25rem]"
          >
            {line.held === undefined ? (
              <>
                <Field label={label(msg("batch.number"), i)} required className="max-sm:col-span-2">
                  <Input
                    value={line.batch}
                    maxLength={50}
                    onChange={(e) => update(line.key, { batch: e.target.value.toUpperCase() })}
                  />
                </Field>
                <Field label={label(msg("batch.expires"), i)}>
                  <Input
                    type="date"
                    value={line.expiryDate}
                    onChange={(e) => update(line.key, { expiryDate: e.target.value })}
                  />
                </Field>
              </>
            ) : (
              <p className="self-center text-sm max-sm:col-span-2 sm:col-span-2">
                <span className="font-medium">{line.batch}</span>
                <span className="ml-3 text-muted">
                  {line.expiryDate
                    ? msg("batch.expiresOn", { date: formatDate(line.expiryDate) })
                    : msg("batch.noExpiry")}
                  {" · "}
                  {msg("batch.here", { quantity: formatNumber(line.held) })}
                </span>
              </p>
            )}
            <Field label={label(msg("batch.quantity"), i)}>
              <AmountInput
                value={line.quantity}
                placeholder={rest !== undefined && rest > 0 ? formatNumber(rest) : undefined}
                onChange={(e) => update(line.key, { quantity: e.target.value })}
              />
            </Field>
            {line.held === undefined && (
              <RemoveLine
                line={i + 1}
                disabled={value.length === 1}
                onClick={() => onChange(value.filter((l) => l.key !== line.key))}
                className="justify-self-end"
              />
            )}
          </li>
        ))}
      </ul>
      <div className="mt-2 flex flex-wrap items-center justify-between gap-3">
        {canAdd && (
          <Button
            variant="ghost"
            size="sm"
            onClick={() => onChange([...value, emptyBatch(Math.max(0, ...value.map((l) => l.key)) + 1)])}
          >
            <Plus aria-hidden />
            {msg("batch.add")}
          </Button>
        )}
        {wrong && (
          <p role="status" className="text-danger text-sm">
            {msg("batch.together", { sum: formatNumber(sum), total: formatNumber(total) })}
          </p>
        )}
      </div>
    </div>
  );
}
