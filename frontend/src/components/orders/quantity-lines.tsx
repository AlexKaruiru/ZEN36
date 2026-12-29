"use client";

import type { ReactNode } from "react";
import { AmountInput, Field } from "@/components/ui";
import { formatMoney, formatNumber } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";

export interface QuantityLine {
  lineNo: number;
  name: string;
  /** Under the name. */
  note?: string;
  ordered: number;
  /** The most that can be entered now. */
  open: number;
  /** Shown when given. */
  unitPrice?: number;
  /** A choice about this line, under it. */
  below?: ReactNode;
}

interface QuantityLinesProps {
  lines: QuantityLine[];
  /** What was typed, by line number. */
  value: Record<number, string>;
  onChange: (value: Record<number, string>) => void;
  /** Above what can still be entered: "Still to come". */
  openLabel: string;
  /** Above the full quantity, when it is not what was ordered. */
  orderedLabel?: string;
  /** Above what is entered: "Received now". */
  label: string;
}

const grid = "lg:grid-cols-[1fr_7rem_8rem_8rem_9rem]";

/** How much of each line of an order: received, delivered or invoiced now. */
export function QuantityLines({
  lines,
  value,
  onChange,
  openLabel,
  orderedLabel,
  label,
}: QuantityLinesProps) {
  const priced = lines.some((l) => l.unitPrice !== undefined);
  const facts = (l: QuantityLine) => [
    { label: orderedLabel ?? msg("doc.ordered"), text: formatNumber(l.ordered) },
    ...(priced ? [{ label: msg("doc.unitPrice"), text: formatMoney(l.unitPrice ?? 0) }] : []),
    { label: openLabel, text: formatNumber(l.open) },
  ];
  const heads = lines[0] ? facts(lines[0]) : [];
  const columns = priced ? grid : "lg:grid-cols-[1fr_7rem_8rem_9rem]";
  return (
    <div>
      <div className={`mb-1.5 hidden gap-3 font-medium text-sm lg:grid ${columns}`} aria-hidden>
        <span>{msg("doc.line")}</span>
        {heads.map((h) => (
          <span key={h.label} className="text-right">
            {h.label}
          </span>
        ))}
        <span className="text-right">{label}</span>
      </div>
      <ul className="space-y-4 lg:space-y-2">
        {lines.map((line) => (
          <li
            key={line.lineNo}
            className={`grid grid-cols-2 items-center gap-3 border-line border-b pb-4 text-sm lg:border-0 lg:pb-0 ${columns}`}
          >
            <span className="col-span-2 font-medium lg:col-span-1 lg:font-normal">
              {line.name}
              {line.note && <span className="block font-normal text-muted text-xs">{line.note}</span>}
            </span>
            {facts(line).map((f) => (
              <span key={f.label} className="tabular-nums lg:text-right">
                <span className="mr-2 text-muted lg:sr-only">{f.label}</span>
                {f.text}
              </span>
            ))}
            <Field
              label={
                <>
                  {label}
                  <span className="sr-only">: {line.name}</span>
                </>
              }
              className="col-start-2 lg:col-start-auto lg:[&>label]:sr-only"
            >
              <AmountInput
                value={value[line.lineNo] ?? ""}
                onChange={(e) => onChange({ ...value, [line.lineNo]: e.target.value })}
              />
            </Field>
            {line.below && <div className="col-span-full">{line.below}</div>}
          </li>
        ))}
      </ul>
    </div>
  );
}
