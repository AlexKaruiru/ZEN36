"use client";

import { msg } from "@/lib/i18n/msg";
import { Select } from "./ui";

/** Which part of a list to show. */
export function ViewSelect<V extends string>({
  views,
  text,
  value,
  onChange,
}: {
  views: V[];
  text: (view: V) => string;
  value: V;
  onChange: (view: V) => void;
}) {
  return (
    <Select aria-label={msg("common.show")} value={value} onChange={(e) => onChange(e.target.value as V)}>
      {views.map((v) => (
        <option key={v} value={v}>
          {text(v)}
        </option>
      ))}
    </Select>
  );
}
