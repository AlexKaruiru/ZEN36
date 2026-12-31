"use client";

import { AmountInput, Button, Field } from "@/components/ui";
import type { OnTheWayLine } from "@/lib/api/inventory/stock";
import { batchText } from "@/lib/batches";
import { formatNumber, parseAmount } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";

interface Came {
  quantity: string;
  missing: string;
}
/** What was typed, by item; with batches, by batch, and the line is what they are together. */
export type Typed = Record<string, Came & { batches?: Record<string, Came> }>;

const nothing: Came = { quantity: "", missing: "" };
const amount = (text: string) => (text.trim() ? parseAmount(text) : 0);
const isTyped = (c: Came) => amount(c.quantity) !== 0 || amount(c.missing) !== 0;
const sum = (all: Came[], of: keyof Came) => {
  const total = Number(all.reduce((s, c) => s + (amount(c[of]) || 0), 0).toFixed(4));
  return total === 0 ? "" : String(total);
};

/** Everything that is still to come has come. */
export const everything = (lines: OnTheWayLine[]): Typed =>
  Object.fromEntries(
    lines.filter((l) => l.left > 0).map((l) => [l.itemCode, { quantity: String(l.left), missing: "" }]),
  );

export const toRequest = (lines: OnTheWayLine[], typed: Typed) =>
  lines.flatMap(({ itemCode }) => {
    const came = typed[itemCode];
    if (!came || !isTyped(came)) return [];
    const batches = Object.entries(came.batches ?? {})
      .filter(([, c]) => isTyped(c))
      .map(([batch, c]) => ({ batch, quantity: amount(c.quantity), missing: amount(c.missing) }));
    return [
      {
        itemCode,
        quantity: amount(came.quantity),
        missing: amount(came.missing),
        batches: came.batches ? batches : null,
      },
    ];
  });

interface ArrivalLinesProps {
  lines: OnTheWayLine[];
  typed?: Typed;
  /** Left out: only shown. */
  onChange?: (typed: Typed) => void;
}

/** Of each item what was sent, came, is missing and still to come; and what comes in now. */
export function ArrivalLines({ lines, typed = {}, onChange }: ArrivalLinesProps) {
  const facts = (l: OnTheWayLine) => [
    { label: msg("way.sent"), text: `${formatNumber(l.sent)} ${l.unit}` },
    { label: msg("way.arrived"), text: formatNumber(l.arrived), none: l.arrived === 0 },
    { label: msg("way.missing"), text: formatNumber(l.missing), none: l.missing === 0 },
    { label: msg("way.waiting"), text: formatNumber(l.waiting), none: l.waiting === 0 },
    { label: msg("way.left"), text: formatNumber(l.left) },
  ];
  const heads = [
    msg("way.sent"),
    msg("way.arrived"),
    msg("way.missing"),
    msg("way.waiting"),
    msg("way.left"),
  ];
  const grid = onChange
    ? "xl:grid-cols-[1fr_6.5rem_5rem_5rem_5rem_5.5rem_8rem_8rem]"
    : "xl:grid-cols-[1fr_7rem_6rem_6rem_6rem_6rem]";
  const set = (code: string, next: Typed[string]) => onChange?.({ ...typed, [code]: next });
  return (
    <div>
      <div className={`mb-1.5 hidden gap-3 font-medium text-sm xl:grid ${grid}`} aria-hidden>
        <span>{msg("doc.line")}</span>
        {(onChange ? [...heads, msg("way.now"), msg("way.missingNow")] : heads).map((h) => (
          <span key={h} className="text-right">
            {h}
          </span>
        ))}
      </div>
      <ul className="space-y-4 xl:space-y-2">
        {lines.map((line) => {
          const came = typed[line.itemCode] ?? nothing;
          const byBatch = typed[line.itemCode]?.batches;
          const setBatch = (batch: string, next: Came) => {
            const batches = { ...byBatch, [batch]: next };
            const all = Object.values(batches);
            set(line.itemCode, { quantity: sum(all, "quantity"), missing: sum(all, "missing"), batches });
          };
          return (
            <li
              key={line.itemCode}
              className={`grid grid-cols-2 items-center gap-3 border-line border-b pb-4 text-sm xl:border-0 xl:pb-0 ${grid}`}
            >
              <span className="col-span-2 font-medium xl:col-span-1 xl:font-normal">{line.itemName}</span>
              {facts(line).map((f) => (
                <span
                  key={f.label}
                  // In a narrow window there are no columns to keep: what is nothing is left out.
                  className={`tabular-nums xl:text-right ${f.none ? "max-xl:hidden" : ""}`}
                >
                  <span className="mr-2 text-muted xl:sr-only">{f.label}</span>
                  {f.text}
                </span>
              ))}
              {onChange && line.left > 0 && (
                <>
                  <CameInputs
                    name={line.itemName}
                    left={line.left}
                    value={came}
                    disabled={byBatch !== undefined}
                    onChange={(next) => set(line.itemCode, next)}
                  />
                  {line.batches.length > 1 && (
                    <div className="col-span-full">
                      {byBatch ? (
                        <div className="space-y-3 rounded-md bg-subtle p-3">
                          {line.batches.map((b) => (
                            <div
                              key={b.batch}
                              className="grid grid-cols-2 items-center gap-3 xl:grid-cols-[1fr_8rem_8rem]"
                            >
                              <span className="col-span-2 xl:col-span-1">{batchText(b)}</span>
                              <CameInputs
                                name={`${line.itemName} ${b.batch}`}
                                left={b.quantity}
                                value={byBatch[b.batch] ?? nothing}
                                onChange={(next) => setBatch(b.batch, next)}
                                labelled
                              />
                            </div>
                          ))}
                          <Button variant="ghost" size="sm" onClick={() => set(line.itemCode, nothing)}>
                            {msg("way.batches.auto")}
                          </Button>
                        </div>
                      ) : (
                        <p className="flex flex-wrap items-center gap-3 text-muted">
                          {msg("way.batches.first")}
                          <Button
                            variant="ghost"
                            size="sm"
                            onClick={() => set(line.itemCode, { ...nothing, batches: {} })}
                          >
                            {msg("batch.choose")}
                          </Button>
                        </p>
                      )}
                    </div>
                  )}
                </>
              )}
            </li>
          );
        })}
      </ul>
    </div>
  );
}

interface CameInputsProps {
  /** For screen readers. */
  name: string;
  left: number;
  value: Came;
  onChange: (value: Came) => void;
  /** Labels are seen on every screen: there is no heading above. */
  labelled?: boolean;
  disabled?: boolean;
}

function CameInputs({ name, left, value, onChange, labelled, disabled }: CameInputsProps) {
  const tooMuch = amount(value.quantity) + amount(value.missing) > left;
  const label = (text: string) => (
    <>
      {text}
      <span className="sr-only">: {name}</span>
    </>
  );
  const className = labelled ? undefined : "xl:[&>label]:sr-only";
  return (
    <div className="col-span-full grid grid-cols-2 items-start gap-3 xl:contents">
      <Field
        label={label(msg("way.now"))}
        className={className}
        error={tooMuch && msg("way.tooMuch", { quantity: formatNumber(left) })}
      >
        <AmountInput
          value={value.quantity}
          disabled={disabled}
          onChange={(e) => onChange({ ...value, quantity: e.target.value })}
        />
      </Field>
      <Field label={label(msg("way.missingNow"))} className={className}>
        <AmountInput
          value={value.missing}
          disabled={disabled}
          onChange={(e) => onChange({ ...value, missing: e.target.value })}
        />
      </Field>
    </div>
  );
}
