"use client";

import { AmountInput, Field, Input, MonthInput, Switch } from "@/components/ui";
import type { Asset, AssetTerms } from "@/lib/api/fa/assets";
import { parseAmount, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { AssetAccountSelect } from "./shared";

/** Empty for a new asset, or what `asset` has now. Until it is posted, its depreciation is what it came with. */
export const blankTerms = (asset?: Asset) => ({
  acquisitionDate: asset?.acquisitionDate ?? today(),
  cost: asset?.cost.toString() ?? "",
  residualValue: asset?.residualValue ? asset.residualValue.toString() : "",
  fundingAccountCode: asset?.fundingAccountCode ?? "",
  startMonth: asset?.depreciationStartMonth ?? "",
  /** From an old register, already partly depreciated. */
  takenOn: Boolean(asset?.accumulatedDepreciation),
  opening: asset?.accumulatedDepreciation ? asset.accumulatedDepreciation.toString() : "",
  openingTo: asset?.depreciatedToMonth ?? "",
});
export type TermsForm = ReturnType<typeof blankTerms>;

export const toTerms = (f: TermsForm): AssetTerms => ({
  acquisitionDate: f.acquisitionDate,
  cost: parseAmount(f.cost),
  residualValue: f.residualValue.trim() ? parseAmount(f.residualValue) : 0,
  fundingAccountCode: f.fundingAccountCode,
  depreciationStartMonth: f.startMonth || null,
  openingAccumulatedDepreciation: f.takenOn ? parseAmount(f.opening) : 0,
  depreciatedToMonth: f.takenOn ? f.openingTo : null,
});

export const termsComplete = (f: TermsForm) =>
  f.fundingAccountCode !== "" && (!f.takenOn || f.openingTo !== "");

/** What it cost, when, and from which month it loses value. For a new asset, and to correct one before it is posted. */
export function TermsFields({
  value,
  onChange,
}: {
  value: TermsForm;
  onChange: (patch: Partial<TermsForm>) => void;
}) {
  return (
    <>
      <Field label={msg("asset.acquired")} required>
        <Input
          type="date"
          value={value.acquisitionDate}
          onChange={(e) => onChange({ acquisitionDate: e.target.value })}
        />
      </Field>
      <Field label={msg("asset.cost")} required>
        <AmountInput value={value.cost} onChange={(e) => onChange({ cost: e.target.value })} />
      </Field>
      <Field label={msg("asset.residual")} hint={msg("asset.residualHint")}>
        <AmountInput
          value={value.residualValue}
          onChange={(e) => onChange({ residualValue: e.target.value })}
        />
      </Field>
      <Field label={msg("asset.funding")} required hint={msg("asset.fundingHint")}>
        <AssetAccountSelect
          type={["Asset", "Liability", "Equity"]}
          value={value.fundingAccountCode}
          onChange={(fundingAccountCode) => onChange({ fundingAccountCode })}
        />
      </Field>
      <Field label={msg("asset.start")} hint={msg("asset.startHint")}>
        <MonthInput value={value.startMonth} onChange={(startMonth) => onChange({ startMonth })} />
      </Field>
      <div className="col-span-full">
        <Switch
          label={msg("asset.takenOn")}
          checked={value.takenOn}
          onCheckedChange={(takenOn) => onChange({ takenOn })}
        />
      </div>
      {value.takenOn && (
        <>
          <Field label={msg("asset.opening")} required>
            <AmountInput value={value.opening} onChange={(e) => onChange({ opening: e.target.value })} />
          </Field>
          <Field label={msg("asset.openingTo")} required hint={msg("asset.openingToHint")}>
            <MonthInput value={value.openingTo} onChange={(openingTo) => onChange({ openingTo })} />
          </Field>
        </>
      )}
    </>
  );
}
