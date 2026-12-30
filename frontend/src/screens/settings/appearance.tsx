"use client";

import { Check, Monitor, Moon, Sun } from "lucide-react";
import { type ReactNode, useId, useState } from "react";
import { useAppearance } from "@/components/appearance-provider";
import { Button, Card, CardBody, Field, Input, PageHeader } from "@/components/ui";
import { cn } from "@/lib/cn";
import { msg } from "@/lib/i18n/msg";
import { type CustomSkin, isCustomSkin, modes, skinIds, skinProps } from "@/lib/theme/skins";

const modeIcons = { light: Sun, dark: Moon, system: Monitor };

function Choice({
  name,
  value,
  checked,
  onPick,
  label,
  children,
  ...rest
}: {
  name: string;
  value: string;
  checked: boolean;
  onPick: () => void;
  label: string;
  children: ReactNode;
  "data-skin"?: string;
  style?: React.CSSProperties;
}) {
  return (
    <label
      className={cn(
        "relative block cursor-pointer overflow-hidden rounded-lg border bg-surface text-ink has-focus-visible:outline-2 has-focus-visible:outline-primary has-focus-visible:outline-offset-2",
        checked ? "border-primary ring-1 ring-primary" : "border-line hover:border-line-strong",
      )}
      {...rest}
    >
      <input type="radio" name={name} value={value} checked={checked} onChange={onPick} className="sr-only" />
      {children}
      <span className="flex items-center justify-between px-3 py-2 font-medium text-sm pointer-coarse:py-3">
        {label}
        {checked && <Check className="size-4 text-primary" aria-hidden />}
      </span>
    </label>
  );
}

/** Pick by eye: each tile is drawn in its own skin, using the current light or dark mode. */
export default function AppearanceScreen() {
  const { skin, mode, companySkin, setSkin, setMode, followCompany } = useAppearance();
  return (
    <div className="space-y-8">
      <PageHeader title={msg("appearance.title")} description={msg("appearance.intro")} />
      <fieldset>
        <legend className="mb-3 font-semibold">{msg("appearance.skin")}</legend>
        <div className="grid grid-cols-2 gap-3 sm:grid-cols-3 lg:grid-cols-5">
          {skinIds.map((id) => (
            <Choice
              key={id}
              name="skin"
              value={id}
              checked={skin === id}
              onPick={() => setSkin(id)}
              label={msg(`skin.${id}`)}
              {...skinProps(id)}
            >
              <span className="flex gap-2 border-line border-b bg-canvas p-3" aria-hidden>
                <span className="w-7 rounded bg-primary-soft" />
                <span className="flex-1 space-y-1.5">
                  <span className="block h-2 w-3/4 rounded-full bg-line-strong" />
                  <span className="block h-2 w-1/2 rounded-full bg-line" />
                  <span className="block h-4 w-12 rounded bg-primary" />
                </span>
              </span>
            </Choice>
          ))}
        </div>
        <OwnColour />
        {companySkin && skin !== companySkin && (
          <Button variant="secondary" className="mt-3" onClick={followCompany}>
            {msg("appearance.followCompany")}
          </Button>
        )}
      </fieldset>
      <fieldset>
        <legend className="mb-3 font-semibold">{msg("appearance.mode")}</legend>
        <div className="grid gap-3 sm:grid-cols-3">
          {modes.map((id) => {
            const Icon = modeIcons[id];
            return (
              <Choice
                key={id}
                name="mode"
                value={id}
                checked={mode === id}
                onPick={() => setMode(id)}
                label={msg(`mode.${id}`)}
              >
                <span className="flex items-center gap-3 px-3 pt-3 text-muted text-sm">
                  <Icon className="size-5 shrink-0" aria-hidden />
                  {msg(`mode.${id}.hint`)}
                </span>
              </Choice>
            );
          })}
        </div>
      </fieldset>
    </div>
  );
}

/** The device's own colour picker, or a typed code such as a company's brand colour. Applies as you pick. */
function OwnColour() {
  const { skin, setSkin } = useAppearance();
  const id = useId();
  const active = isCustomSkin(skin);
  const [colour, setColour] = useState<CustomSkin>(active ? skin : "#7b4b2a");
  const [typed, setTyped] = useState<string>(colour);
  const wrong = !isCustomSkin(typed.trim());

  const pick = (value: string) => {
    setTyped(value);
    const next = value.trim();
    if (!isCustomSkin(next)) return;
    setColour(next);
    setSkin(next);
  };

  return (
    <Card className={cn("mt-3", active && "border-primary ring-1 ring-primary")}>
      <CardBody className="flex flex-col gap-4 sm:flex-row sm:items-start">
        <div className="flex flex-1 items-start gap-3">
          <input
            id={id}
            type="color"
            value={colour}
            onClick={() => pick(colour)} // the shown colour applies at once: choosing it again fires no change
            onChange={(e) => pick(e.target.value)}
            className="size-11 shrink-0 cursor-pointer rounded-md border border-line-strong bg-surface p-1"
          />
          <div>
            <label htmlFor={id} className="flex cursor-pointer items-center gap-2 font-medium text-sm">
              {active ? msg("skin.custom") : msg("appearance.pick")}
              {active && <Check className="size-4 text-primary" aria-hidden />}
            </label>
            <p className="text-muted text-sm">{msg("appearance.pickHint")}</p>
          </div>
        </div>
        <Field
          label={msg("appearance.hex")}
          error={wrong ? msg("appearance.hexError") : undefined}
          className="sm:w-56"
        >
          <Input value={typed} maxLength={7} spellCheck={false} onChange={(e) => pick(e.target.value)} />
        </Field>
      </CardBody>
    </Card>
  );
}
