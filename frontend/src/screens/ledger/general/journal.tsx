"use client";

import { useQuery } from "@tanstack/react-query";
import { useEffect, useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { PreviewButton } from "@/components/documents/preview";
import { JournalLink } from "@/components/ledger/links";
import { useAccounts } from "@/components/ledger/pickers";
import { QueryState } from "@/components/query-state";
import {
  Alert,
  Button,
  Card,
  CardBody,
  type Column,
  DataTable,
  Facts,
  Field,
  Input,
  PageHeader,
  StatusBadge,
  toast,
} from "@/components/ui";
import { useCan, useScreenTab, useWorkspace } from "@/components/workspace/workspace";
import { clientApi } from "@/lib/api/client";
import type { JournalEntry } from "@/lib/api/types";
import type { Doc } from "@/lib/documents/document";
import { formatDate, formatDateTime, formatMoney, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { moduleName } from "@/lib/screens";

export default function JournalScreen() {
  const { params } = useScreenTab();
  const id = params.id ?? "";
  const journal = useQuery({ queryKey: ["ledger", "journal", id], queryFn: () => clientApi.journal(id) });
  return <QueryState query={journal}>{(entry) => <Journal entry={entry} />}</QueryState>;
}

function Journal({ entry }: { entry: JournalEntry }) {
  const { setTitle } = useScreenTab();
  const title = msg("ledger.journal.title", { number: entry.number });
  useEffect(() => setTitle(title), [setTitle, title]);
  const canReverse = useCan("fin.journals.reverse");
  const [reversing, setReversing] = useState(false);
  const { data: accounts = [] } = useAccounts();

  type Line = JournalEntry["lines"][number];
  const nameOf = new Map(accounts.map((a) => [a.id, a.name]));
  const columns: Column<{ line: Line; key: string }>[] = [
    {
      id: "account",
      header: msg("ledger.col.account"),
      meta: { primary: true },
      cell: ({ row: { original } }) =>
        `${original.line.accountCode} ${nameOf.get(original.line.accountId) ?? ""}`,
    },
    { id: "memo", header: msg("ledger.col.memo"), cell: ({ row }) => row.original.line.memo },
    ...(["debit", "credit"] as const).map((side) => ({
      id: side,
      header: msg(`ledger.col.${side}`),
      meta: { numeric: true },
      cell: ({ row }: { row: { original: { line: Line } } }) =>
        row.original.line[side] === 0 ? "" : formatMoney(row.original.line[side]),
    })),
  ];

  const asPaper = (): Doc => ({
    title: msg("file.journal"),
    number: String(entry.number),
    fileName: title,
    facts: [
      { label: msg("ledger.journal.date"), value: entry.entryDate },
      { label: msg("ledger.journal.reference"), value: entry.reference },
      { label: msg("ledger.journal.postedBy"), value: entry.postedBy },
      { label: msg("ledger.col.status"), value: entry.status },
    ],
    tables: [
      {
        columns: [
          { label: msg("ledger.col.account") },
          { label: msg("ledger.col.memo") },
          { label: msg("ledger.col.debit"), kind: "money" },
          { label: msg("ledger.col.credit"), kind: "money" },
        ],
        rows: entry.lines.map((l) => ({
          cells: [
            `${l.accountCode} ${nameOf.get(l.accountId) ?? ""}`.trim(),
            l.memo,
            l.debit || null,
            l.credit || null,
          ],
        })),
        total: [msg("ledger.col.total"), null, entry.totalDebit, entry.totalDebit], // always equal
      },
    ],
    notes: [entry.description],
  });

  return (
    <>
      <PageHeader
        title={
          <span className="flex items-center gap-3">
            {title}
            <StatusBadge status={entry.status} />
          </span>
        }
        description={entry.description}
        actions={
          <>
            <PreviewButton of={asPaper} />
            {canReverse && entry.status === "Posted" && (
              <Button variant="secondary" onClick={() => setReversing(true)}>
                {msg("ledger.journal.reverse")}
              </Button>
            )}
          </>
        }
      />
      <div className="space-y-6">
        <Card>
          <CardBody>
            <Facts
              items={[
                { label: msg("ledger.journal.date"), value: formatDate(entry.entryDate) },
                { label: msg("ledger.journal.reference"), value: entry.reference },
                { label: msg("ledger.col.total"), value: formatMoney(entry.totalDebit) },
                {
                  label: msg("ledger.col.from"),
                  value: entry.sourceModule && moduleName(entry.sourceModule),
                },
                { label: msg("ledger.journal.postedBy"), value: entry.postedBy },
                {
                  label: msg("ledger.journal.postedAt"),
                  value: entry.postedAt && formatDateTime(entry.postedAt),
                },
                {
                  label: msg("ledger.journal.reverses"),
                  value: entry.reversesJournalId && <JournalLink id={entry.reversesJournalId} />,
                },
                {
                  label: msg("ledger.journal.reversedBy"),
                  value: entry.reversedByJournalId && <JournalLink id={entry.reversedByJournalId} />,
                },
              ]}
            />
          </CardBody>
        </Card>
        <DataTable
          label={msg("ledger.journal.lines")}
          columns={columns}
          rows={entry.lines.map((line, i) => ({ line, key: String(i) }))}
          rowId={(row) => row.key}
          searchable={false}
          pageSize={100}
        />
      </div>
      {reversing && <ReverseJournal entry={entry} onClose={() => setReversing(false)} />}
    </>
  );
}

function ReverseJournal({ entry, onClose }: { entry: JournalEntry; onClose: () => void }) {
  const { open } = useWorkspace();
  const [entryDate, setEntryDate] = useState(today);
  const [description, setDescription] = useState("");
  const other = entry.sourceModule && entry.sourceModule !== "fin" ? moduleName(entry.sourceModule) : null;
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("ledger.reverse.title", { number: entry.number })}
      description={msg("ledger.reverse.intro")}
      submitLabel={msg("ledger.journal.reverse")}
      action={() =>
        clientApi.reverseJournal(entry.id, { entryDate, description: description.trim() || null })
      }
      refresh={[["ledger"]]}
      onDone={(reversal) => {
        toast.success(msg("ledger.journal.posted", { number: reversal.number }));
        open(`/ledger/journals/${reversal.id}`);
      }}
    >
      {other && <Alert tone="warning">{msg("ledger.reverse.otherModule", { module: other })}</Alert>}
      <Field label={msg("ledger.journal.date")} required>
        <Input type="date" value={entryDate} onChange={(e) => setEntryDate(e.target.value)} />
      </Field>
      <Field label={msg("ledger.journal.description")}>
        <Input
          value={description}
          maxLength={500}
          placeholder={msg("ledger.reverse.description", { number: entry.number })}
          onChange={(e) => setDescription(e.target.value)}
        />
      </Field>
    </ActionDialog>
  );
}
