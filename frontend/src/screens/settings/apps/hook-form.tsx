"use client";

import { useQuery } from "@tanstack/react-query";
import { useMemo, useState } from "react";
import { EntryTable } from "@/components/entry-table";
import { ProblemMessage } from "@/components/problem-message";
import {
  Alert,
  Button,
  Card,
  CardBody,
  CardFooter,
  CardHeader,
  DataTable,
  Field,
  Input,
  Select,
  SuggestInput,
  Switch,
  Textarea,
  toast,
} from "@/components/ui";
import { useSubmit } from "@/components/use-submit";
import { useCan, useScreenTab } from "@/components/workspace/workspace";
import type { ConnectedApp } from "@/lib/api/settings/apps";
import { type HookTrial, hooksApi, type ImportHook } from "@/lib/api/settings/hooks";
import { formatNumber } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { previewColumns } from "@/screens/import/import-screen";
import { importKinds } from "@/screens/import/kinds";
import { bestRecords, matchFields, placesIn, readSample, recordPlaces } from "./sample";

interface HookFormProps {
  app: ConnectedApp;
  /** Leave out for a new one. */
  hook?: ImportHook;
  onSaved: (hook: ImportHook) => void;
  onCancel?: () => void;
}

type Filled = Record<string, string>;

/** Which list, and where each field stands in what the other system sends; an example fills most of it in. */
export function HookForm({ app, hook, onSaved, onCancel }: HookFormProps) {
  const targets = useQuery({ queryKey: ["iam", "import-targets"], queryFn: hooksApi.targets });
  const { setUnsaved } = useScreenTab();
  const [name, setName] = useState(hook?.name ?? "");
  const [target, setTarget] = useState(hook?.target ?? "");
  const [rowsAt, setRowsAt] = useState(hook?.rowsAt ?? "");
  const [sample, setSample] = useState("");
  const [from, setFrom] = useState<Filled>(() =>
    Object.fromEntries((hook?.fields ?? []).map((f) => [f.field, f.from ?? ""])),
  );
  const [value, setValue] = useState<Filled>(() =>
    Object.fromEntries((hook?.fields ?? []).map((f) => [f.field, f.value ?? ""])),
  );
  const [active, setActive] = useState(hook?.isActive ?? true);
  const [trial, setTrial] = useState<HookTrial | null>(null);
  const saving = useSubmit();
  const trying = useSubmit();

  const may = targets.data?.filter((t) => app.permissions.includes(t.permission)) ?? [];
  const kind = importKinds.find((k) => k.target === target);
  const chosen = targets.data?.find((t) => t.code === target);
  const canTry = useCan(chosen?.permission ?? "");
  const read = useMemo(() => (sample.trim() ? readSample(sample) : undefined), [sample]);
  const records = useMemo(() => recordPlaces(read), [read]);
  const places = useMemo(
    () => placesIn(records.find((p) => p.path === rowsAt.trim())?.first),
    [records, rowsAt],
  );
  const columns = useMemo(() => (kind ? previewColumns(kind) : []), [kind]);

  /** Fills in what the example tells; what was typed stays. */
  const suggest = (code: string, text: string) => {
    const list = importKinds.find((k) => k.target === code);
    const best = list && bestRecords(list, readSample(text));
    if (!best) return;
    setRowsAt(best.path);
    setFrom((now) => ({ ...best.fields, ...Object.fromEntries(Object.entries(now).filter(([, p]) => p)) }));
  };
  const request = () => ({
    target,
    rowsAt: rowsAt.trim() || null,
    fields: (kind?.columns ?? [])
      .map(({ key }) => ({
        field: key,
        from: from[key]?.trim() || null,
        value: value[key]?.trim() || null,
      }))
      .filter((f) => f.from || f.value),
  });
  const save = saving.run(async () => {
    const all = { ...request(), name: name.trim(), isActive: active };
    const saved = hook ? await hooksApi.change(app.id, hook.id, all) : await hooksApi.create(app.id, all);
    toast.success(msg("party.saved", { name: saved.name }));
    setUnsaved(false);
    onSaved(saved);
  });
  const tryIt = trying.run(async () => {
    setTrial(null);
    setTrial(await hooksApi.tryOut(app.id, { ...request(), sample }));
  });

  if (targets.isSuccess && may.length === 0) return <Alert>{msg("hook.noList")}</Alert>;
  return (
    <form onSubmit={save} className="space-y-6">
      <Card>
        <CardBody className="grid gap-4 sm:grid-cols-2">
          <Field label={msg("hook.list")} required hint={msg("hook.listHint")}>
            <Select
              value={target}
              disabled={Boolean(hook)}
              onChange={(e) => {
                setTarget(e.target.value);
                setTrial(null);
                setFrom({});
                setValue({});
                suggest(e.target.value, sample);
              }}
            >
              <option value="" />
              {importKinds
                .filter((k) => k === kind || may.some((t) => t.code === k.target))
                .map((k) => (
                  <option key={k.target} value={k.target}>
                    {msg(k.listTitle)}
                  </option>
                ))}
            </Select>
          </Field>
          <Field label={msg("app.name")} required hint={msg("hook.nameHint")}>
            <Input value={name} maxLength={100} onChange={(e) => setName(e.target.value)} />
          </Field>
          <Field label={msg("hook.sample")} hint={msg("hook.sampleHint")} className="sm:col-span-2">
            <Textarea
              rows={8}
              spellCheck={false}
              className="font-mono text-xs"
              value={sample}
              onChange={(e) => {
                setSample(e.target.value);
                setTrial(null);
                suggest(target, e.target.value);
              }}
            />
          </Field>
          {sample.trim() && read === undefined && (
            <Alert tone="warning" className="sm:col-span-2">
              {msg("hook.notJson")}
            </Alert>
          )}
        </CardBody>
      </Card>
      {kind && (
        <Card>
          <CardHeader title={msg("hook.fields")} description={msg("hook.fieldsHint")} />
          <CardBody className="space-y-4">
            <Field label={msg("hook.rowsAt")} hint={msg("hook.rowsAtHint")}>
              <SuggestInput
                className="max-w-md font-mono text-sm"
                maxLength={200}
                value={rowsAt}
                suggestions={records.map((p) => p.path)}
                onChange={(e) => {
                  const path = e.target.value;
                  setRowsAt(path);
                  const first = records.find((p) => p.path === path.trim())?.first;
                  if (first) setFrom(matchFields(kind, placesIn(first)));
                }}
              />
            </Field>
            <EntryTable
              label={msg("hook.fields")}
              first={msg("hook.field")}
              columns={[msg("hook.from"), msg("hook.value")]}
              rows={kind.columns.map((c) => {
                const label = msg(c.label);
                const example = places.find((p) => p.path === from[c.key]?.trim())?.example;
                return {
                  id: c.key,
                  name: c.required ? `${label} *` : label,
                  hint: example ? msg("hook.example", { example: example.slice(0, 40) }) : undefined,
                  cells: [
                    <SuggestInput
                      key="from"
                      aria-label={msg("hook.fromOf", { field: label })}
                      className="min-w-40 font-mono text-sm"
                      maxLength={200}
                      value={from[c.key] ?? ""}
                      suggestions={places.map((p) => p.path)}
                      onChange={(e) => setFrom({ ...from, [c.key]: e.target.value })}
                    />,
                    <Input
                      key="value"
                      aria-label={msg("hook.valueOf", { field: label })}
                      className="min-w-28"
                      maxLength={200}
                      value={value[c.key] ?? ""}
                      onChange={(e) => setValue({ ...value, [c.key]: e.target.value })}
                    />,
                  ],
                };
              })}
            />
            <Switch label={msg("hook.active")} checked={active} onCheckedChange={setActive} />
            <ProblemMessage problem={saving.problem ?? trying.problem} />
          </CardBody>
          <CardFooter>
            {onCancel && (
              <Button variant="secondary" onClick={onCancel}>
                {msg("common.cancel")}
              </Button>
            )}
            {canTry && (
              <Button variant="secondary" disabled={!sample.trim()} loading={trying.busy} onClick={tryIt}>
                {msg("hook.try")}
              </Button>
            )}
            <Button type="submit" loading={saving.busy}>
              {msg("hook.save")}
            </Button>
          </CardFooter>
        </Card>
      )}
      {kind && trial && (
        <div className="space-y-4" role="status">
          {trial.problems.length === 0 ? (
            <Alert tone="success">{msg("hook.tried", { count: formatNumber(trial.rows.length) })}</Alert>
          ) : (
            <Problems of={trial.problems} />
          )}
          {trial.rows.length > 0 && (
            <DataTable
              label={msg("import.preview")}
              columns={columns}
              rows={trial.rows.map((values, i) => ({
                number: i + 1,
                values: values as Record<string, string | number | null>,
              }))}
              rowId={(r) => String(r.number)}
              preview={false}
            />
          )}
        </div>
      )}
    </form>
  );
}

/** What is wrong, record by record. */
export function Problems({ of: problems }: { of: HookTrial["problems"] }) {
  return (
    <Alert tone="danger" title={msg("import.problems", { count: formatNumber(problems.length) })}>
      <ul className="space-y-1">
        {problems.map((p) => (
          <li key={`${p.row} ${p.message}`}>{msg("hook.problem", { row: p.row, message: p.message })}</li>
        ))}
      </ul>
    </Alert>
  );
}
