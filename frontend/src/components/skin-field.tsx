"use client";

import { msg } from "@/lib/i18n/msg";
import { type CustomSkin, isCustomSkin, isSkin, type Skin, skinIds, skinProps } from "@/lib/theme/skins";
import { Field, Input, Select } from "./ui";

const own = "own";
const start: CustomSkin = "#7b4b2a";

/** A colour of the screens: a ready-made one, any other by its code, or none ("" = the usual one). */
export function SkinField({
  label,
  hint,
  value,
  onChange,
}: {
  label: string;
  hint?: string;
  /** A skin, "", or a code that is not complete yet. */
  value: string;
  onChange: (value: string) => void;
}) {
  const custom = value.startsWith("#");
  return (
    <div className="space-y-2">
      <Field label={label} hint={hint}>
        <Select
          value={custom ? own : value}
          onChange={(e) => onChange(e.target.value === own ? start : e.target.value)}
        >
          <option value="">{msg("skin.usual")}</option>
          {skinIds.map((id) => (
            <option key={id} value={id}>
              {msg(`skin.${id}`)}
            </option>
          ))}
          <option value={own}>{msg("skin.other")}</option>
        </Select>
      </Field>
      <div className="flex items-end gap-3">
        {custom && (
          <Field
            label={msg("appearance.hex")}
            className="grow"
            error={isCustomSkin(value) ? undefined : msg("appearance.hexError")}
          >
            <Input
              value={value}
              maxLength={7}
              onChange={(e) => onChange(`#${e.target.value.replace(/^#/, "")}`)}
            />
          </Field>
        )}
        {custom && (
          <input
            type="color"
            aria-label={msg("appearance.pick")}
            value={isCustomSkin(value) ? value : start}
            onChange={(e) => onChange(e.target.value)}
            className="h-9 w-11 shrink-0 cursor-pointer rounded-md border border-line-strong bg-surface p-1 pointer-coarse:h-11"
          />
        )}
        {isSkin(value) && (
          <span
            {...skinProps(value as Skin)}
            className="inline-flex h-9 items-center rounded-md bg-primary px-4 font-medium text-on-primary text-sm pointer-coarse:h-11"
            aria-hidden
          >
            {msg("skin.sample")}
          </span>
        )}
      </div>
    </div>
  );
}
