"use client";

import { Combobox, Field, Input, Select, Switch } from "@/components/ui";
import type { Setting, Settings } from "@/lib/api/settings/settings";
import { msg } from "@/lib/i18n/msg";

type MessageId = Parameters<typeof msg>[0];

const listOf = { Account: "accounts", Currency: "currencies", Warehouse: "warehouses" } as const;

/** Words for a key the backend gives; undefined when there are none. */
const words = (id: string) => {
  const text = msg(id as MessageId);
  return text === id ? undefined : text;
};

export const settingName = (key: string) => words(`settings.item.${key}`) ?? key;

export const isApproval = (key: string) => key.startsWith("Approvals:");

/** Its name where it stands alone: "Approval: Customer invoices". */
export const fullSettingName = (key: string) =>
  isApproval(key) ? msg("settings.approvalOf", { name: settingName(key) }) : settingName(key);

/** A value as people read it: "On", "5100 Cost of sales". */
export function settingText(
  setting: Setting | undefined,
  value: string | null | undefined,
  lists?: Settings,
) {
  if (!value) return msg("settings.notSet");
  switch (setting?.kind) {
    case "Flag":
      return msg(value === "true" ? "settings.on" : "settings.off");
    case "Choice":
      return words(`settings.choice.${value}`) ?? value;
    case "Account":
    case "Currency":
    case "Warehouse": {
      const name = lists?.[listOf[setting.kind]].find((c) => c.code === value)?.name;
      return name ? `${value} ${name}` : value;
    }
    default:
      return value;
  }
}

/** Why a value cannot be saved; undefined when it can. The backend checks again. */
export function settingProblem(setting: Setting, value: string) {
  if (setting.kind !== "Number") return undefined;
  const { min, max } = { min: setting.min ?? 0, max: setting.max ?? Number.MAX_SAFE_INTEGER };
  const fits = /^\d{1,9}$/.test(value.trim()) && Number(value) >= min && Number(value) <= max;
  return fits ? undefined : msg("settings.wholeNumber", { min, max });
}

interface SettingFieldProps {
  setting: Setting;
  lists: Settings;
  value: string;
  onChange: (value: string) => void;
}

/** A setting's name and explanation with the control that fits its kind, and what is wrong with the value. */
export function SettingField(props: SettingFieldProps) {
  const { setting, value, onChange } = props;
  const name = settingName(setting.key);
  if (setting.kind === "Flag") {
    const help = words(`settings.help.${setting.key}`);
    return (
      <div className="max-w-xl space-y-1">
        <Switch
          label={name}
          checked={value === "true"}
          onCheckedChange={(on) => onChange(String(on))}
          aria-describedby={help && `help-${setting.key}`}
        />
        {help && (
          <p id={`help-${setting.key}`} className="text-muted text-sm">
            {help}
          </p>
        )}
      </div>
    );
  }
  return (
    <Field
      label={name}
      hint={words(`settings.help.${setting.key}`)}
      error={settingProblem(setting, value)}
      className="max-w-md"
    >
      <Control {...props} />
    </Field>
  );
}

function Control({ setting, lists, value, onChange }: SettingFieldProps) {
  switch (setting.kind) {
    case "Number":
      return (
        <Input
          inputMode="numeric"
          className="max-w-32"
          value={value}
          maxLength={9}
          onChange={(e) => onChange(e.target.value)}
        />
      );
    case "Choice":
      return (
        <Select value={value} onChange={(e) => onChange(e.target.value)}>
          {setting.choices.map((c) => (
            <option key={c} value={c}>
              {settingText(setting, c)}
            </option>
          ))}
        </Select>
      );
    case "Account":
    case "Currency":
    case "Warehouse": {
      const fits = lists[listOf[setting.kind]].filter(
        (c) => setting.kind !== "Account" || setting.choices.includes(c.type ?? ""),
      );
      const options = fits.map((c) => ({ value: c.code, label: `${c.code} ${c.name}` }));
      // Set in the file, but closed or never added: show it, or it looks as if nothing is set.
      if (value && !fits.some((c) => c.code === value)) {
        options.unshift({ value, label: msg("settings.notFound", { code: value }) });
      }
      return (
        <Combobox options={options} value={value} onChange={onChange} placeholder={msg("settings.pick")} />
      );
    }
    default:
      return (
        <Input
          value={value}
          maxLength={setting.max ?? undefined}
          onChange={(e) => onChange(e.target.value)}
        />
      );
  }
}
