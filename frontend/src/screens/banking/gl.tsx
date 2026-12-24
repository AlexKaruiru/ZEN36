"use client";

import { useQuery } from "@tanstack/react-query";
import { FileUp } from "lucide-react";
import { useMemo, useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { QueryState } from "@/components/query-state";
import {
  Alert,
  Button,
  type Column,
  DataTable,
  DateRange,
  EmptyState,
  Facts,
  Field,
  FileInput,
  Input,
  PageHeader,
  Textarea,
  toast,
} from "@/components/ui";
import { useCan, useWorkspace } from "@/components/workspace/workspace";
import { bankingApi, type GlDay } from "@/lib/api/banking/banking";
import { addDays, formatDate, formatMoney, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { DayBadge, dayTitle, paths, refresh } from "./shared";
import { readTotals } from "./totals-file";

const columns: Column<GlDay>[] = [
  {
    accessorKey: "businessDate",
    header: msg("banking.gl.date"),
    meta: { primary: true },
    cell: ({ row }) => formatDate(row.original.businessDate),
  },
  { accessorKey: "lines", header: msg("banking.gl.lines"), meta: { numeric: true } },
  {
    accessorKey: "debit",
    header: msg("ledger.col.debit"),
    meta: { numeric: true },
    cell: ({ row }) => formatMoney(row.original.debit),
  },
  {
    accessorKey: "credit",
    header: msg("ledger.col.credit"),
    meta: { numeric: true },
    cell: ({ row }) => formatMoney(row.original.credit),
  },
  { accessorKey: "journalNumber", header: msg("banking.gl.journal"), meta: { numeric: true } },
  {
    accessorKey: "status",
    header: msg("ledger.col.status"),
    cell: ({ row }) => <DayBadge day={row.original} />,
  },
];

export default function GlScreen() {
  const { open } = useWorkspace();
  const canImport = useCan("bnk.gl.import");
  const [range, setRange] = useState(() => ({ from: addDays(today(), -31), to: today() }));
  const [importing, setImporting] = useState(false);
  const days = useQuery({
    queryKey: ["banking", "days", range],
    queryFn: () => bankingApi.days(range.from, range.to),
  });
  return (
    <>
      <PageHeader
        title={msg("menu.bnk.gl")}
        description={msg("banking.gl.intro")}
        actions={
          canImport && (
            <Button onClick={() => setImporting(true)}>
              <FileUp aria-hidden />
              {msg("banking.gl.import")}
            </Button>
          )
        }
      />
      <div className="space-y-4">
        {/* Both days are needed: an emptied one keeps what it was. */}
        <DateRange value={range} onChange={(r) => r.from && r.to && setRange(r)} />
        <QueryState query={days}>
          {(all) => (
            <DataTable
              label={msg("menu.bnk.gl")}
              columns={columns}
              rows={all}
              rowId={(d) => d.businessDate}
              onRowClick={(d) => open(`${paths.gl}/${d.businessDate}`)}
              searchable={false}
              preview
              empty={<EmptyState title={msg("banking.gl.empty")} />}
            />
          )}
        </QueryState>
      </div>
      {importing && (
        <ImportDialog onClose={() => setImporting(false)} onSaved={(date) => open(`${paths.gl}/${date}`)} />
      )}
    </>
  );
}

/** Reads the day's totals in the browser, shows whether they balance, and only then sends them. */
function ImportDialog({ onClose, onSaved }: { onClose: () => void; onSaved: (date: string) => void }) {
  const [date, setDate] = useState(() => addDays(today(), -1));
  const [chosen, setChosen] = useState<File | null>(null);
  const [text, setText] = useState("");
  const file = useMemo(() => readTotals(text), [text]);
  const difference = Math.round((file.debit - file.credit) * 100) / 100;
  const shown = file.problems.slice(0, 5);
  const ready = file.lines.length > 0 && file.problems.length === 0;
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("banking.gl.import")}
      description={msg("banking.gl.importBody")}
      submitLabel={msg("banking.gl.importSubmit")}
      disabled={!ready || difference !== 0}
      action={() => bankingApi.importDay(date, file.lines)}
      refresh={refresh}
      onDone={(day) => {
        toast.success(msg("party.saved", { name: dayTitle(day.businessDate) }));
        onSaved(day.businessDate);
      }}
    >
      <Field label={msg("banking.gl.date")} required className="max-w-48">
        <Input type="date" max={today()} value={date} onChange={(e) => setDate(e.target.value)} />
      </Field>
      <Field label={msg("bank.import.file")}>
        <FileInput
          value={chosen}
          accept=".csv,.txt,.tsv,text/csv,text/plain"
          onChange={async (f) => {
            setChosen(f);
            setText(await f.text());
          }}
        />
      </Field>
      <Field label={msg("bank.import.paste")} hint={msg("banking.gl.importHint")}>
        <Textarea
          rows={5}
          value={text}
          spellCheck={false}
          className="whitespace-pre font-mono text-xs"
          onChange={(e) => {
            setChosen(null);
            setText(e.target.value);
          }}
        />
      </Field>
      {file.noHeader && <Alert tone="warning">{msg("banking.gl.noHeader")}</Alert>}
      {file.problems.length > 0 && (
        <Alert tone="danger" title={msg("bank.import.problems", { count: file.problems.length })}>
          <ul>
            {shown.map((p) => (
              <li key={p.row}>{msg(`banking.gl.bad.${p.reason}`, { row: p.row })}</li>
            ))}
            {file.problems.length > shown.length && <li>…</li>}
          </ul>
        </Alert>
      )}
      {ready && difference !== 0 && (
        <Alert tone="danger">
          {msg("banking.gl.unbalanced", { amount: formatMoney(Math.abs(difference)) })}
        </Alert>
      )}
      {file.lines.length > 0 && (
        <Facts
          items={[
            { label: msg("banking.gl.lines"), value: file.lines.length },
            { label: msg("ledger.col.debit"), value: formatMoney(file.debit) },
            { label: msg("ledger.col.credit"), value: formatMoney(file.credit) },
            { label: msg("banking.gl.skipped"), value: file.skipped > 0 && file.skipped },
          ]}
        />
      )}
    </ActionDialog>
  );
}
