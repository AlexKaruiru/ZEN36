"use client";

import { useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { toastSaved } from "@/components/journal-records";
import { AmountInput, Field, Input, Select } from "@/components/ui";
import { useWorkspace } from "@/components/workspace/workspace";
import { type AdjustmentKind, type Asset, assetsApi } from "@/lib/api/fa/assets";
import type { AccountType } from "@/lib/api/types";
import { addDays, endOfMonth, formatMoney, formatMonth, parseAmount, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { AssetAccountSelect, AssetSelect, paths, refresh, useAssets } from "./shared";

/** Each kind of change, and the accounts its other side may go to (the backend checks the same). */
const adjustmentKinds: Record<AdjustmentKind, AccountType[]> = {
  Addition: ["Asset", "Liability", "Equity"],
  Revaluation: ["Equity"],
  Impairment: ["Expense"],
};
export const allAdjustmentKinds = Object.keys(adjustmentKinds) as AdjustmentKind[];

interface ChangeDialogProps {
  /** Leave out to let the user choose one. */
  asset?: Asset;
  onClose: () => void;
}

/** The asset the dialog is about, and the field to choose it when it was not given. */
function useChosenAsset(given: Asset | undefined) {
  const [id, setId] = useState("");
  const { data = [] } = useAssets();
  return {
    chosen: given ?? data.find((a) => a.id === id),
    field: !given && (
      <Field label={msg("asset.one")} required>
        <AssetSelect value={id} onChange={setId} />
      </Field>
    ),
  };
}

/** A month already charged takes no more changes in value, so the date starts after it. */
export function firstAdjustmentDate(asset: Asset | undefined): string {
  const next = asset?.depreciatedToMonth && addDays(endOfMonth(asset.depreciatedToMonth), 1);
  return next && next > today() ? next : today();
}

export function AdjustDialog({ asset, kind: first, onClose }: ChangeDialogProps & { kind?: AdjustmentKind }) {
  const { open } = useWorkspace();
  const { chosen, field } = useChosenAsset(asset);
  const [kind, setKind] = useState<AdjustmentKind>(first ?? "Addition");
  const [typedDate, setDate] = useState("");
  const date = typedDate || firstAdjustmentDate(chosen);
  const [amount, setAmount] = useState("");
  const [account, setAccount] = useState("");
  const [reason, setReason] = useState("");
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={asset ? msg("asset.changeOne", { name: asset.name }) : msg("asset.change")}
      description={msg(`asset.kindBody.${kind}`)}
      submitLabel={msg("asset.saveChange")}
      disabled={!chosen || !account}
      action={() =>
        assetsApi.createAdjustment({
          assetId: chosen?.id ?? "",
          kind,
          date,
          amount: parseAmount(amount),
          contraAccountCode: account,
          reason: reason.trim(),
        })
      }
      refresh={refresh}
      onDone={(saved) => {
        toastSaved(saved);
        open(`${paths.adjustments}/${saved.id}`);
      }}
    >
      {field}
      <Field label={msg("asset.kind")} required>
        <Select
          value={kind}
          onChange={(e) => {
            setKind(e.target.value as AdjustmentKind);
            setAccount(""); // another kind takes other accounts
          }}
        >
          {allAdjustmentKinds.map((k) => (
            <option key={k} value={k}>
              {msg(`asset.kind.${k}`)}
            </option>
          ))}
        </Select>
      </Field>
      <div className="grid grid-cols-2 gap-4">
        <Field
          label={msg("doc.amount")}
          required
          hint={chosen && msg("asset.bookValueNow", { value: formatMoney(chosen.netBookValue) })}
        >
          <AmountInput value={amount} onChange={(e) => setAmount(e.target.value)} />
        </Field>
        <Field
          label={msg("ledger.journal.date")}
          required
          hint={
            chosen?.depreciatedToMonth &&
            msg("asset.chargedUpTo", { month: formatMonth(chosen.depreciatedToMonth) })
          }
        >
          <Input type="date" value={date} onChange={(e) => setDate(e.target.value)} />
        </Field>
      </div>
      <Field label={msg(`asset.contra.${kind}`)} required>
        <AssetAccountSelect type={adjustmentKinds[kind]} value={account} onChange={setAccount} />
      </Field>
      <Field label={msg("approval.reason")} required>
        <Input value={reason} maxLength={200} onChange={(e) => setReason(e.target.value)} />
      </Field>
    </ActionDialog>
  );
}

export function DisposeDialog({ asset, onClose }: ChangeDialogProps) {
  const { open } = useWorkspace();
  const { chosen, field } = useChosenAsset(asset);
  const [date, setDate] = useState(() => today());
  const [proceeds, setProceeds] = useState("");
  const [account, setAccount] = useState("");
  const [reason, setReason] = useState("");
  const received = proceeds.trim() ? parseAmount(proceeds) : 0;
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={asset ? msg("asset.disposeOne", { name: asset.name }) : msg("asset.dispose")}
      description={msg("asset.disposeBody")}
      submitLabel={msg("asset.saveDisposal")}
      disabled={!chosen || (received > 0 && !account)}
      action={() =>
        assetsApi.createDisposal({
          assetId: chosen?.id ?? "",
          disposalDate: date,
          proceeds: received,
          proceedsAccountCode: received > 0 ? account : null,
          reason: reason.trim(),
        })
      }
      refresh={refresh}
      onDone={(saved) => {
        toastSaved(saved);
        open(`${paths.disposals}/${saved.id}`);
      }}
    >
      {field}
      <div className="grid grid-cols-2 gap-4">
        <Field label={msg("asset.proceeds")} hint={msg("asset.proceedsHint")}>
          <AmountInput value={proceeds} onChange={(e) => setProceeds(e.target.value)} />
        </Field>
        <Field label={msg("ledger.journal.date")} required>
          <Input type="date" value={date} onChange={(e) => setDate(e.target.value)} />
        </Field>
      </div>
      {received > 0 && (
        <Field label={msg("asset.receivedInto")} required>
          <AssetAccountSelect type={["Asset"]} value={account} onChange={setAccount} />
        </Field>
      )}
      <Field label={msg("approval.reason")} required>
        <Input value={reason} maxLength={200} onChange={(e) => setReason(e.target.value)} />
      </Field>
      {chosen && !Number.isNaN(received) && (
        <p className="text-sm" aria-live="polite">
          {msg("asset.bookValueNow", { value: formatMoney(chosen.netBookValue) })}{" "}
          {gainText(received - chosen.netBookValue)}
        </p>
      )}
    </ActionDialog>
  );
}

/** "A loss of 80,000.00." */
export const gainText = (gain: number) =>
  gain === 0
    ? msg("asset.noGain")
    : msg(gain > 0 ? "asset.gain" : "asset.loss", { amount: formatMoney(Math.abs(gain)) });
