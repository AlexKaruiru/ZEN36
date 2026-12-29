"use client";

import { useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { AddLine, RemoveLine } from "@/components/line-buttons";
import { AmountInput, Field, Input, toast } from "@/components/ui";
import { type PayItem, payrollApi } from "@/lib/api/hr/payroll";
import { addDays, endOfMonth, parseAmount, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { refresh } from "./shared";

interface Band {
  key: number;
  from: string;
  rate: string;
}

const optional = (text: string) => (text.trim() ? parseAmount(text) : null);

/** A rate from a day on. Starts from the last one, so a small change in the law is a small change here. */
export function RateDialog({ item, onClose }: { item: PayItem; onClose: () => void }) {
  const last = item.rates.at(-1);
  const banded = item.method === "Bands";
  const flat = item.method === "Flat";
  const [from, setFrom] = useState(() =>
    last ? addDays(endOfMonth(today()), 1) : `${today().slice(0, 4)}-01-01`,
  );
  const [rate, setRate] = useState(last?.rate?.toString() ?? "");
  const [cap, setCap] = useState(last?.cap?.toString() ?? "");
  const [minimum, setMinimum] = useState(last?.minimum?.toString() ?? "");
  const [amount, setAmount] = useState(last?.amount?.toString() ?? "");
  const [relief, setRelief] = useState(last?.relief?.toString() ?? "");
  const [bands, setBands] = useState<Band[]>(
    () =>
      last?.bands.map((b, key) => ({ key, from: b.from.toString(), rate: b.rate.toString() })) ?? [
        { key: 0, from: "0", rate: "" },
      ],
  );
  const change = (key: number, patch: Partial<Band>) =>
    setBands((all) => all.map((b) => (b.key === key ? { ...b, ...patch } : b)));
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={`${msg("pay.rate.new")}: ${item.name}`}
      description={msg("pay.rate.newBody")}
      submitLabel={msg("pay.rate.save")}
      action={() =>
        payrollApi.addRate(item.code, {
          effectiveFrom: from,
          rate: banded || flat ? null : parseAmount(rate),
          cap: flat ? null : optional(cap),
          minimum: banded || flat ? null : optional(minimum),
          amount: flat ? parseAmount(amount) : null,
          relief: banded ? optional(relief) : null,
          bands: banded ? bands.map((b) => ({ from: parseAmount(b.from), rate: parseAmount(b.rate) })) : null,
        })
      }
      refresh={refresh}
      onDone={(saved) => toast.success(msg("party.saved", { name: saved.name }))}
    >
      <Field label={msg("pay.from")} required hint={msg("pay.fromHint")}>
        <Input type="date" value={from} onChange={(e) => setFrom(e.target.value)} />
      </Field>
      {flat && (
        <Field label={msg("doc.amount")} required hint={msg("pay.amountHint")}>
          <AmountInput value={amount} onChange={(e) => setAmount(e.target.value)} />
        </Field>
      )}
      {banded && (
        <>
          {bands.map((band, i) => (
            <div key={band.key} className="flex items-end gap-2">
              <Field label={msg("pay.bandFrom")} required hideLabel={i > 0} className="flex-1">
                <AmountInput
                  value={band.from}
                  readOnly={i === 0} // the first band always starts at nothing
                  onChange={(e) => change(band.key, { from: e.target.value })}
                />
              </Field>
              <Field label={msg("pay.percent")} required hideLabel={i > 0} className="w-28">
                <AmountInput value={band.rate} onChange={(e) => change(band.key, { rate: e.target.value })} />
              </Field>
              <RemoveLine
                line={i + 1}
                disabled={i === 0}
                onClick={() => setBands((all) => all.filter((b) => b.key !== band.key))}
              />
            </div>
          ))}
          <AddLine
            onClick={() =>
              setBands((all) => [...all, { key: Math.max(...all.map((b) => b.key)) + 1, from: "", rate: "" }])
            }
          />
          <Field label={msg("pay.relief")} hint={msg("pay.reliefHint")}>
            <AmountInput value={relief} onChange={(e) => setRelief(e.target.value)} />
          </Field>
        </>
      )}
      {item.method === "Percent" && (
        <>
          <Field label={msg("pay.percent")} required>
            <AmountInput value={rate} onChange={(e) => setRate(e.target.value)} />
          </Field>
          <Field label={msg("pay.minimum")} hint={msg("pay.minimumHint")}>
            <AmountInput value={minimum} onChange={(e) => setMinimum(e.target.value)} />
          </Field>
        </>
      )}
      {!flat && (
        <Field label={msg("pay.cap")} hint={msg("pay.capHint")}>
          <AmountInput value={cap} onChange={(e) => setCap(e.target.value)} />
        </Field>
      )}
    </ActionDialog>
  );
}
