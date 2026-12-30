"use client";

import { useQuery } from "@tanstack/react-query";
import { useMemo, useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { Alert, Checkbox, Facts, Field, Input, Textarea, toast } from "@/components/ui";
import { bankApi } from "@/lib/api/ledger/bank";
import { readText } from "@/lib/delimited";
import { formatDate, formatMoney } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { importedBefore, readStatement } from "./statement-file";

/** Reads a bank statement in the browser, shows what it understood, and only then sends the lines. */
export function ImportDialog({
  account,
  name,
  onClose,
}: {
  account: string;
  name: string;
  onClose: () => void;
}) {
  const [text, setText] = useState("");
  const [leaveOut, setLeaveOut] = useState(true);
  const existing = useQuery({
    queryKey: ["ledger", "bank", "statement", account],
    queryFn: () => bankApi.statement(account),
  });
  const file = useMemo(() => readStatement(text), [text]);
  const repeats = useMemo(() => importedBefore(file.lines, existing.data ?? []), [file, existing.data]);
  const lines = leaveOut ? file.lines.filter((l) => !repeats.has(l)) : file.lines;
  const days = lines.map((l) => l.lineDate).sort();
  const total = (sign: 1 | -1) =>
    formatMoney(lines.reduce((sum, l) => (l.amount * sign > 0 ? sum + Math.abs(l.amount) : sum), 0));
  const shown = file.problems.slice(0, 5);

  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("bank.import.title", { name })}
      description={msg("bank.import.intro")}
      submitLabel={msg("bank.import.submit", { count: lines.length })}
      // Without the lines of before, repeats cannot be seen.
      disabled={lines.length === 0 || file.problems.length > 0 || !existing.data}
      action={() => bankApi.importStatement(account, lines)}
      refresh={[["ledger", "bank"]]}
      onDone={(saved) => toast.success(msg("bank.import.done", { count: saved.length }))}
    >
      <Field label={msg("bank.import.file")}>
        <Input
          type="file"
          accept=".csv,.txt,.tsv,text/csv,text/plain"
          className="py-1.5"
          onChange={async (e) => {
            const chosen = e.target.files?.[0];
            if (chosen) setText(await readText(chosen));
          }}
        />
      </Field>
      <Field label={msg("bank.import.paste")} hint={msg("bank.import.hint")}>
        <Textarea
          rows={5}
          value={text}
          spellCheck={false}
          className="whitespace-pre font-mono text-xs"
          onChange={(e) => setText(e.target.value)}
        />
      </Field>
      {file.noHeader && <Alert tone="warning">{msg("bank.import.noHeader")}</Alert>}
      {file.problems.length > 0 && (
        <Alert tone="danger" title={msg("bank.import.problems", { count: file.problems.length })}>
          <ul>
            {shown.map((p) => (
              <li key={p.row}>{msg(`bank.import.bad.${p.reason}`, { row: p.row })}</li>
            ))}
            {file.problems.length > shown.length && <li>…</li>}
          </ul>
        </Alert>
      )}
      {repeats.size > 0 && (
        <Checkbox
          checked={leaveOut}
          onCheckedChange={(on) => setLeaveOut(on === true)}
          label={msg("bank.import.repeats", { count: repeats.size })}
        />
      )}
      {lines.length > 0 && (
        <Facts
          items={[
            { label: msg("bank.import.lines"), value: lines.length },
            { label: msg("common.from"), value: formatDate(days[0] ?? "") },
            { label: msg("common.to"), value: formatDate(days.at(-1) ?? "") },
            { label: msg("bank.kind.Receipt"), value: total(1) },
            { label: msg("bank.kind.Payment"), value: total(-1) },
            { label: msg("bank.import.skipped"), value: file.skipped > 0 && file.skipped },
          ]}
        />
      )}
    </ActionDialog>
  );
}
