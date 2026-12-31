"use client";

import { useQuery } from "@tanstack/react-query";
import { useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { PreviewButton } from "@/components/documents/preview";
import { PostingBadge } from "@/components/posting";
import { AmountInput, Badge, Facts, Field, Textarea, toast } from "@/components/ui";
import { posApi, type Sale, type Shift } from "@/lib/api/pos/pos";
import { formatDateTime, formatMoney, formatNumber, parseAmount } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { salePaper } from "./papers";

export const paths = { shifts: "/pos/shifts" };

export const useTills = () => useQuery({ queryKey: ["pos", "tills"], queryFn: posApi.tills });
export const useMethods = () => useQuery({ queryKey: ["pos", "methods"], queryFn: posApi.methods });

/** A closed shift is posted, or refused with a reason, like an approved document. */
export const asPosted = (shift: Shift) => ({
  number: shift.number,
  status: shift.status === "Closed" ? ("Approved" as const) : ("Pending" as const),
  postedAt: shift.posted ? (shift.closedAt ?? null) : null,
  postingError: shift.postingError ?? null,
});

export function ShiftBadge({ shift }: { shift: Shift }) {
  if (shift.status === "Open") return <Badge tone="primary">{msg("shift.open")}</Badge>;
  if (shift.status === "Counting") return <Badge tone="warning">{msg("shift.toCount")}</Badge>;
  return <PostingBadge record={asPosted(shift)} done={msg("shift.closed")} />;
}

/** A cashier is not told the sums of a shift before the drawer is counted. */
export const moneyOrNot = (amount: number | null | undefined) =>
  typeof amount === "number" && formatMoney(amount);

/** Counted against expected: exact, short or over. */
export function Difference({ variance }: { variance: number | null | undefined }) {
  if (variance === null || variance === undefined) return null;
  if (variance === 0) return msg("shift.exact");
  return (
    <span className={variance < 0 ? "text-danger" : "text-warning"}>
      {msg(variance < 0 ? "shift.short" : "shift.over", { amount: formatMoney(Math.abs(variance)) })}
    </span>
  );
}

/** Frees the till for the next cashier; the drawer goes along and is counted later. */
export function CountLaterDialog({
  shift,
  onClose,
  onDone,
}: {
  shift: Shift;
  onClose: () => void;
  onDone?: () => void;
}) {
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("shift.endOne", { till: shift.tillCode })}
      description={msg("shift.endBody")}
      submitLabel={msg("shift.end")}
      action={() => posApi.endSelling(shift.id)}
      refresh={[["pos"]]}
      onDone={() => {
        toast.success(msg("shift.isEnded", { till: shift.tillCode, number: shift.number }));
        onDone?.();
      }}
    />
  );
}

/** Cash-up. It does not say how much there should be, so the drawer is really counted. */
export function CloseShiftDialog({
  shift,
  onClose,
  onDone,
}: {
  shift: Shift;
  onClose: () => void;
  onDone?: (closed: Shift) => void;
}) {
  const [counted, setCounted] = useState("");
  const [note, setNote] = useState("");
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("shift.closeOne", { number: shift.number })}
      description={msg("shift.closeBody")}
      submitLabel={msg("shift.close")}
      disabled={Number.isNaN(parseAmount(counted))}
      action={() =>
        posApi.closeShift(shift.id, { countedCash: parseAmount(counted), note: note.trim() || null })
      }
      refresh={[["pos"], ["inv"], ["ledger"]]}
      onDone={(closed) => {
        if (closed.posted) toast.success(msg("shift.isClosed", { number: closed.number }));
        onDone?.(closed);
      }}
    >
      <Field label={msg("shift.counted")} required hint={msg("shift.countedHint")}>
        <AmountInput value={counted} onChange={(e) => setCounted(e.target.value)} />
      </Field>
      <Field label={msg("ledger.col.memo")}>
        <Textarea value={note} maxLength={500} rows={2} onChange={(e) => setNote(e.target.value)} />
      </Field>
    </ActionDialog>
  );
}

/** What the goods cost without offers. */
export const beforeOffers = (sale: Sale) =>
  Math.round(sale.lines.reduce((sum, l) => sum + l.gross + l.discount, 0) * 100) / 100;

/** What was sold and how it was paid, as on the customer's slip. */
export function Receipt({ sale }: { sale: Sale }) {
  const tax = sale.lines.reduce((sum, l) => sum + l.tax, 0);
  return (
    <div className="space-y-4 text-sm">
      <div className="flex justify-end">
        <PreviewButton size="sm" of={() => salePaper(sale)} />
      </div>
      <ul className="divide-y divide-line border-line border-y">
        {sale.lines.map((l) => (
          <li key={l.lineNo} className="flex justify-between gap-4 py-2">
            <span className="min-w-0">
              <span className="block truncate font-medium">{l.description}</span>
              <span className="text-muted tabular-nums">
                {formatNumber(l.quantity)} × {formatMoney(l.unitPrice)}
              </span>
              {l.discount > 0 && (
                <span className="block text-success tabular-nums">
                  {l.offerName} −{formatMoney(l.discount)}
                </span>
              )}
            </span>
            <span className="tabular-nums">{formatMoney(l.gross)}</span>
          </li>
        ))}
      </ul>
      <dl className="space-y-1 tabular-nums [&>div]:flex [&>div]:justify-between [&>div]:gap-4">
        <div className="font-semibold text-base">
          <dt>{msg("ledger.col.total")}</dt>
          <dd>{formatMoney(sale.total)}</dd>
        </div>
        <div className="text-muted">
          <dt>{msg("sale.taxIncluded")}</dt>
          <dd>{formatMoney(tax)}</dd>
        </div>
        {sale.payments.map((p, i) => (
          // biome-ignore lint/suspicious/noArrayIndexKey: payments of a finished sale never change places
          <div key={i}>
            <dt>
              {p.methodCode} {p.reference}
            </dt>
            <dd>{formatMoney(p.amount)}</dd>
          </div>
        ))}
        <div>
          <dt>{msg("sale.change")}</dt>
          <dd>{formatMoney(sale.change)}</dd>
        </div>
      </dl>
      <Facts
        items={[
          { label: msg("sale.soldAt"), value: formatDateTime(sale.soldAt) },
          { label: msg("sale.soldBy"), value: sale.createdBy },
          { label: msg("sale.customer"), value: sale.customerName },
          { label: msg("sale.voidReason"), value: sale.voidReason, wide: true },
        ]}
      />
    </div>
  );
}
