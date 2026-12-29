"use client";

import { type ComponentProps, createContext, type ReactNode, useContext } from "react";
import { MoveButtons } from "@/components/move-buttons";
import { Alert, Button, Checkbox, Field, Input, Select, Switch, Textarea } from "@/components/ui";
import type { ClientOptions, ClientSetup } from "@/lib/api/clients/clients";
import { type MessageId, msg } from "@/lib/i18n/msg";
import { moduleName } from "@/lib/screens";
import { withNeeds, withoutIt } from "./modules";
import { missingText, type SetupField, stepOf, valueText } from "./shared";

interface Editing {
  setup: ClientSetup;
  set: (values: Partial<ClientSetup>) => void;
}

/** The setup being filled in, so that a field needs only its name. */
export const SetupContext = createContext<Editing | null>(null);

function useSetup(field: SetupField) {
  const editing = useContext(SetupContext);
  if (!editing) throw new Error("outside SetupContext");
  return {
    value: editing.setup[field],
    set: (value: string | number | boolean | null) => editing.set({ [field]: value } as Partial<ClientSetup>),
  };
}

interface FieldOf {
  of: SetupField;
  hint?: MessageId;
}

const label = (field: SetupField) => msg(`client.f.${field}` as MessageId);
const help = (hint?: MessageId) => hint && msg(hint);

export function Text({ of, hint, ...props }: FieldOf & ComponentProps<"input">) {
  const { value, set } = useSetup(of);
  return (
    <Field label={label(of)} hint={help(hint)}>
      <Input
        maxLength={200}
        {...props}
        value={(value as string | null) ?? ""}
        onChange={(e) => set(e.target.value || null)}
      />
    </Field>
  );
}

export function Whole({ of, hint, min, max }: FieldOf & { min: number; max: number }) {
  const { value, set } = useSetup(of);
  return (
    <Field label={label(of)} hint={help(hint)}>
      <Input
        type="number"
        min={min}
        max={max}
        className="max-w-32"
        value={(value as number | null) ?? ""}
        onChange={(e) => set(e.target.value === "" ? null : Math.trunc(Number(e.target.value)))}
      />
    </Field>
  );
}

export function Long({ of, hint }: FieldOf) {
  const { value, set } = useSetup(of);
  return (
    <Field label={label(of)} hint={help(hint)} className="sm:col-span-2">
      <Textarea
        maxLength={2000}
        value={(value as string | null) ?? ""}
        onChange={(e) => set(e.target.value || null)}
      />
    </Field>
  );
}

export function Choice({
  of,
  hint,
  values,
  onPick,
}: FieldOf & { values: string[]; onPick?: (value: string) => void }) {
  const { value, set } = useSetup(of);
  return (
    <Field label={label(of)} hint={help(hint)}>
      <Select
        value={(value as string | null) ?? ""}
        onChange={(e) => {
          set(e.target.value || null);
          onPick?.(e.target.value);
        }}
      >
        <option value="" />
        {values.map((v) => (
          <option key={v} value={v}>
            {valueText(of, v)}
          </option>
        ))}
      </Select>
    </Field>
  );
}

export function OnOff({ of, hint }: FieldOf) {
  const { value, set } = useSetup(of);
  return (
    <div className="space-y-1">
      <Switch label={label(of)} checked={value === true} onCheckedChange={set} />
      {hint && <p className="text-muted text-xs">{msg(hint)}</p>}
    </div>
  );
}

/** Ticks on the left, the order of the menu on the right. */
export function ModuleTicks({ setup, set, options }: Editing & { options: ClientOptions }) {
  const chosen = setup.modules;
  const change = (modules: string[]) =>
    set({ modules, noApprovalIn: setup.noApprovalIn.filter((m) => modules.includes(m)) });
  return (
    <>
      <fieldset className="space-y-2">
        <legend className="mb-1 font-medium text-sm">{msg("client.f.modules")}</legend>
        <p className="mb-2 text-muted text-xs">{msg("client.h.modules")}</p>
        {options.modules.map(({ code }) => (
          <Checkbox
            key={code}
            label={moduleName(code)}
            checked={chosen.includes(code)}
            onCheckedChange={(on) =>
              change(on ? withNeeds(chosen, code, options.modules) : withoutIt(chosen, code, options.modules))
            }
          />
        ))}
      </fieldset>
      <ol className="space-y-1">
        {chosen.map((code, i) => (
          <li key={code} className="flex items-center justify-between gap-2 rounded-md bg-subtle px-3 py-1">
            <span className="text-sm">
              {i + 1}. {moduleName(code)}
            </span>
            <MoveButtons name={moduleName(code)} list={chosen} index={i} onChange={change} />
          </li>
        ))}
      </ol>
    </>
  );
}

/** What is still missing, each with a way to its step. */
export function CheckStep({
  missing,
  onGo,
  children,
}: {
  missing: string[];
  onGo: (step: string) => void;
  children: ReactNode;
}) {
  return (
    <>
      <div className="sm:col-span-2">
        {missing.length === 0 ? (
          <Alert tone="success">{msg("client.nothingMissing")}</Alert>
        ) : (
          <Alert tone="warning" title={msg("client.missing")}>
            <ul className="mt-1 flex flex-wrap gap-1.5">
              {missing.map((m) => (
                <li key={m}>
                  <Button variant="secondary" size="sm" onClick={() => onGo(stepOf(m))}>
                    {missingText(m)}
                  </Button>
                </li>
              ))}
            </ul>
          </Alert>
        )}
      </div>
      {children}
    </>
  );
}
