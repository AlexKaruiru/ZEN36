"use client";

import { useQuery } from "@tanstack/react-query";
import { type ReactNode, useState } from "react";
import { useDocumentForm } from "@/components/documents/correct";
import { ItemSelect, useItemGroups, useItems } from "@/components/inventory/pickers";
import { ProblemMessage } from "@/components/problem-message";
import { QueryState } from "@/components/query-state";
import {
  Alert,
  AmountInput,
  Button,
  Card,
  CardBody,
  CardFooter,
  Checkbox,
  Combobox,
  Field,
  Input,
  Section,
  Select,
} from "@/components/ui";
import { useSubmit } from "@/components/use-submit";
import { useScreenTab } from "@/components/workspace/workspace";
import { type Offer, type OfferKind, type OfferRequest, stockApi } from "@/lib/api/inventory/stock";
import { addDays, parseAmount, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { offerSays, shortTime } from "./offer-parts";
import { paths } from "./shared";

const kinds: OfferKind[] = ["PercentOff", "AmountOff", "SetPrice", "BuyGet"];
const weekDays: Offer["days"] = [
  "Monday",
  "Tuesday",
  "Wednesday",
  "Thursday",
  "Friday",
  "Saturday",
  "Sunday",
];

const blank = () => ({
  name: "",
  kind: "PercentOff" as OfferKind,
  value: "",
  quantity: "",
  freeQuantity: "1",
  firstDay: today(),
  lastDay: addDays(today(), 6),
  days: weekDays,
  from: "",
  to: "",
  items: [] as string[],
  groups: [] as string[],
});
type Form = ReturnType<typeof blank>;

const formOf = (o: Offer): Form => ({
  name: o.name,
  kind: o.kind,
  value: String(o.value),
  quantity: o.quantity === null ? "" : String(o.quantity),
  freeQuantity: String(o.freeQuantity ?? 1),
  firstDay: o.firstDay,
  lastDay: o.lastDay,
  days: o.days,
  from: shortTime(o.from),
  to: shortTime(o.to),
  items: o.items,
  groups: o.groups,
});

const count = (text: string) => (text.trim() ? parseAmount(text) : null);

const requestOf = (f: Form): OfferRequest => ({
  name: f.name.trim(),
  kind: f.kind,
  value: parseAmount(f.value),
  quantity: count(f.quantity),
  freeQuantity: f.kind === "BuyGet" ? count(f.freeQuantity) : null,
  firstDay: f.firstDay,
  lastDay: f.lastDay,
  days: weekDays.filter((d) => f.days.includes(d)),
  from: f.from ? `${f.from}:00` : null,
  to: f.to ? `${f.to}:00` : null,
  items: f.items,
  groups: f.groups,
});

/** Whether it can be sent; the backend says what else is wrong. */
const isComplete = (r: OfferRequest) =>
  r.name !== "" &&
  r.value > 0 &&
  (r.kind === "PercentOff" || r.kind === "AmountOff" || (r.quantity ?? 0) > 0) &&
  (r.kind !== "BuyGet" || (r.freeQuantity ?? 0) > 0) &&
  Boolean(r.firstDay && r.lastDay) &&
  r.days?.length !== 0;

export function CorrectOfferScreen() {
  const id = useScreenTab().params.id ?? "";
  const found = useQuery({ queryKey: ["inv", "offer", id], queryFn: () => stockApi.offer(id) });
  return <QueryState query={found}>{(o) => <NewOfferScreen correcting={o} />}</QueryState>;
}

export default function NewOfferScreen({ correcting }: { correcting?: Offer }) {
  const { setUnsaved } = useScreenTab();
  const { busy, problem, run } = useSubmit();
  const { header, submitLabel, done } = useDocumentForm(correcting && { number: correcting.code });
  const [form, setForm] = useState(() => (correcting ? formOf(correcting) : blank()));
  const { data: items = [] } = useItems();
  const { data: groups = [] } = useItemGroups();
  const set = (patch: Partial<Form>) => {
    setForm((f) => ({ ...f, ...patch }));
    setUnsaved(true);
  };
  const request = requestOf(form);
  const complete = isComplete(request);
  const isSet = form.kind === "SetPrice" || form.kind === "BuyGet";
  const save = run(async () => {
    const saved = correcting
      ? await stockApi.correctOffer(correcting.id, request)
      : await stockApi.createOffer(request);
    done(
      { ...saved, number: saved.code },
      {
        path: `${paths.offers}/${saved.id}`,
        queryKey: ["inv", "offer", saved.id],
        refresh: [["inv"], ["pos", "catalog"]],
        said: msg("offer.saved", { name: saved.name }),
      },
    );
  });
  const amountLabel = {
    PercentOff: "offer.percent",
    AmountOff: "offer.amount",
    SetPrice: "offer.setPrice",
    BuyGet: "offer.getPercent",
  } as const;
  const quantityLabel = { SetPrice: "offer.setSize", BuyGet: "offer.buy" } as const;
  return (
    <>
      {header(msg("offer.new"), msg("offer.new.intro"))}
      <Card className="max-w-3xl">
        <form onSubmit={save}>
          <CardBody className="space-y-8">
            {correcting?.state === "Running" && <Alert tone="warning" title={msg("offer.correctBody")} />}
            <div className="space-y-4">
              <Field label={msg("offer.name")} required hint={msg("offer.nameHint")}>
                <Input value={form.name} maxLength={60} onChange={(e) => set({ name: e.target.value })} />
              </Field>
              <Field label={msg("offer.kind")} hint={msg(`offer.kindHint.${form.kind}`)}>
                <Select
                  value={form.kind}
                  onChange={(e) => {
                    const kind = e.target.value as OfferKind;
                    set({ kind, value: kind === "BuyGet" ? "100" : "", quantity: "" });
                  }}
                >
                  {kinds.map((k) => (
                    <option key={k} value={k}>
                      {msg(`offer.kind.${k}`)}
                    </option>
                  ))}
                </Select>
              </Field>
              <div className="grid items-start gap-4 sm:grid-cols-3">
                {isSet && (
                  <Count
                    label={msg(quantityLabel[form.kind as keyof typeof quantityLabel])}
                    required
                    value={form.quantity}
                    onChange={(quantity) => set({ quantity })}
                  />
                )}
                {form.kind === "BuyGet" && (
                  <Count
                    label={msg("offer.get")}
                    required
                    value={form.freeQuantity}
                    onChange={(freeQuantity) => set({ freeQuantity })}
                  />
                )}
                <Field
                  label={msg(amountLabel[form.kind])}
                  required
                  hint={form.kind === "BuyGet" ? msg("offer.getPercentHint") : undefined}
                >
                  <AmountInput value={form.value} onChange={(e) => set({ value: e.target.value })} />
                </Field>
                {!isSet && (
                  <Count
                    label={msg("offer.from")}
                    hint={msg("offer.fromHint")}
                    value={form.quantity}
                    onChange={(quantity) => set({ quantity })}
                  />
                )}
              </div>
              {complete && (
                <p aria-live="polite" className="rounded-md bg-subtle px-4 py-3 font-medium">
                  {offerSays({
                    ...request,
                    quantity: request.quantity ?? null,
                    freeQuantity: request.freeQuantity ?? null,
                  })}
                </p>
              )}
            </div>

            <Section title={msg("offer.for")}>
              <div className="space-y-4">
                <p className="text-muted text-sm">{msg("offer.forHint")}</p>
                <div className="grid items-start gap-6 sm:grid-cols-2">
                  <Chosen
                    names={form.groups.map((c) => [c, groups.find((g) => g.code === c)?.name ?? c])}
                    onRemove={(code) => set({ groups: form.groups.filter((c) => c !== code) })}
                  >
                    <Field label={msg("offer.addGroup")}>
                      <Combobox
                        value=""
                        placeholder={msg("offer.addGroup")}
                        onChange={(code) => code && set({ groups: [...form.groups, code] })}
                        options={groups
                          .filter((g) => g.isActive && !form.groups.includes(g.code))
                          .map((g) => ({ value: g.code, label: g.name, hint: g.code }))}
                      />
                    </Field>
                  </Chosen>
                  <Chosen
                    names={form.items.map((c) => [c, items.find((i) => i.code === c)?.name ?? c])}
                    onRemove={(code) => set({ items: form.items.filter((c) => c !== code) })}
                  >
                    <Field label={msg("offer.addItem")}>
                      <ItemSelect
                        value=""
                        except={form.items}
                        onChange={(code) => code && set({ items: [...form.items, code] })}
                      />
                    </Field>
                  </Chosen>
                </div>
              </div>
            </Section>

            <Section title={msg("offer.when")}>
              <div className="space-y-4">
                <div className="grid grid-cols-2 gap-4 lg:grid-cols-4">
                  <Field label={msg("offer.firstDay")} required>
                    <Input
                      type="date"
                      value={form.firstDay}
                      onChange={(e) => set({ firstDay: e.target.value })}
                    />
                  </Field>
                  <Field label={msg("offer.lastDay")} required>
                    <Input
                      type="date"
                      min={form.firstDay}
                      value={form.lastDay}
                      onChange={(e) => set({ lastDay: e.target.value })}
                    />
                  </Field>
                  <Field label={msg("offer.fromTime")}>
                    <Input type="time" value={form.from} onChange={(e) => set({ from: e.target.value })} />
                  </Field>
                  <Field label={msg("offer.toTime")}>
                    <Input type="time" value={form.to} onChange={(e) => set({ to: e.target.value })} />
                  </Field>
                </div>
                <p className="text-muted text-sm">{msg("offer.hoursHint")}</p>
                <fieldset className="flex flex-wrap gap-x-5 gap-y-2">
                  <legend className="mb-2 font-medium text-sm">{msg("offer.days")}</legend>
                  {weekDays.map((d) => (
                    <Checkbox
                      key={d}
                      label={msg(`desk.day.${d}`)}
                      checked={form.days.includes(d)}
                      onCheckedChange={(on) =>
                        set({ days: on === true ? [...form.days, d] : form.days.filter((x) => x !== d) })
                      }
                    />
                  ))}
                </fieldset>
              </div>
            </Section>
            <ProblemMessage problem={problem} />
          </CardBody>
          <CardFooter>
            <Button type="submit" loading={busy} disabled={!complete}>
              {submitLabel(msg("offer.save"))}
            </Button>
          </CardFooter>
        </form>
      </Card>
    </>
  );
}

/** A whole number of units. */
function Count({
  label,
  hint,
  required,
  value,
  onChange,
}: {
  label: string;
  hint?: string;
  required?: boolean;
  value: string;
  onChange: (value: string) => void;
}) {
  return (
    <Field label={label} hint={hint} required={required}>
      <Input
        type="number"
        min={1}
        max={1000}
        className="text-right tabular-nums"
        value={value}
        onChange={(e) => onChange(e.target.value)}
      />
    </Field>
  );
}

/** What was chosen, each with a way to take it off again, above the box (`children`) that adds one more. */
function Chosen({
  names,
  onRemove,
  children,
}: {
  /** Code and name. */
  names: [string, string][];
  onRemove: (code: string) => void;
  children: ReactNode;
}) {
  return (
    <div className="space-y-2">
      {children}
      {names.length > 0 && (
        <ul className="divide-y divide-line rounded-lg border border-line text-sm">
          {names.map(([code, name]) => (
            <li key={code} className="flex items-center justify-between gap-3 py-1 pr-1 pl-3">
              <span className="min-w-0 truncate">{name}</span>
              <Button
                variant="ghost"
                size="sm"
                aria-label={msg("offer.remove", { name })}
                onClick={() => onRemove(code)}
              >
                {msg("common.remove")}
              </Button>
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}
