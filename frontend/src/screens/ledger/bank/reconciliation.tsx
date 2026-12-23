"use client";

import { keepPreviousData, useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { Trash2 } from "lucide-react";
import { useEffect, useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { BankSelect, useBankAccounts } from "@/components/ledger/bank";
import { ProblemMessage } from "@/components/problem-message";
import { QueryState } from "@/components/query-state";
import {
  Alert,
  Badge,
  Button,
  Card,
  CardBody,
  type Column,
  DataTable,
  EmptyState,
  Facts,
  Field,
  Input,
  PageHeader,
  Section,
  Select,
  TextLink,
  toast,
} from "@/components/ui";
import { ScreenLink, useCan, useScreenTab } from "@/components/workspace/workspace";
import { type BookLine, bankApi, type Reconciliation, type StatementLine } from "@/lib/api/ledger/bank";
import { toProblem } from "@/lib/api/problem";
import { formatDate, formatMoney, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { blankEntry, type EntryDraft, EntryFields, entryRequest } from "./entry-form";
import { ImportDialog } from "./import-dialog";
import { amountOn } from "./shared";

/** From the menu with a choice of account; from an account's page with that one. */
export default function ReconciliationScreen() {
  const { params, setTitle } = useScreenTab();
  const { data: banks = [] } = useBankAccounts();
  const [chosen, setChosen] = useState("");
  const active = banks.filter((b) => b.isActive);
  // Only a single account is chosen for you: a statement imported into the wrong one is hard to undo.
  const account = params.code || chosen || (active.length === 1 ? (active[0]?.code ?? "") : "");
  const [asOf, setAsOf] = useState(() => today());
  const [importing, setImporting] = useState(false);
  const canEdit = useCan("fin.bank.edit");
  const name = banks.find((b) => b.code === account)?.name ?? account;
  const title = params.code ? msg("bank.reconcileOne", { name }) : msg("menu.fin.bank_reconciliation");
  useEffect(() => {
    if (params.code) setTitle(title);
  }, [params.code, setTitle, title]);

  const queries = useQueryClient();
  const autoMatch = useMutation({
    mutationFn: () => bankApi.autoMatch(account),
    onSuccess: ({ matched }) => {
      queries.invalidateQueries({ queryKey: ["ledger", "bank"] });
      toast.success(msg(matched ? "bank.autoMatched" : "bank.autoMatchedNone", { count: matched }));
    },
  });
  const reconciliation = useQuery({
    queryKey: ["ledger", "bank", "reconciliation", account, asOf],
    queryFn: () => bankApi.reconciliation(account, asOf),
    enabled: account !== "",
    // Another date: keep the figures until the new ones are there. Another account: never show the old one's.
    placeholderData: (previous, query) =>
      query?.queryKey[3] === account ? keepPreviousData(previous) : undefined,
  });

  return (
    <>
      <PageHeader
        title={title}
        description={msg("bank.reconciliation.intro")}
        actions={
          canEdit &&
          account && (
            <>
              <Button variant="secondary" onClick={() => setImporting(true)}>
                {msg("bank.import")}
              </Button>
              <Button loading={autoMatch.isPending} onClick={() => autoMatch.mutate()}>
                {msg("bank.autoMatch")}
              </Button>
            </>
          )
        }
      />
      <div className="mb-6 grid gap-4 sm:max-w-xl sm:grid-cols-2">
        {!params.code && (
          <Field label={msg("bank.account")}>
            <BankSelect value={account} onChange={setChosen} includeInactive />
          </Field>
        )}
        <Field label={msg("bank.asOf")}>
          <Input type="date" value={asOf} onChange={(e) => setAsOf(e.target.value || today())} />
        </Field>
      </div>
      {autoMatch.error && (
        <div className="mb-6">
          <ProblemMessage problem={toProblem(autoMatch.error)} />
        </div>
      )}
      {account ? (
        <QueryState query={reconciliation}>
          {(r) => <Balances key={account} account={account} of={r} canEdit={canEdit} />}
        </QueryState>
      ) : (
        <Card>
          <EmptyState title={msg(banks.length === 0 ? "bank.accounts.empty" : "bank.pick")} />
        </Card>
      )}
      {importing && <ImportDialog account={account} name={name} onClose={() => setImporting(false)} />}
    </>
  );
}

type Doing = { what: "match" | "book" | "remove" | "unmatch"; line: StatementLine };

function Balances({ account, of: r, canEdit }: { account: string; of: Reconciliation; canEdit: boolean }) {
  const [doing, setDoing] = useState<Doing | null>(null);
  const close = () => setDoing(null);
  const statement = useQuery({
    queryKey: ["ledger", "bank", "statement", account],
    queryFn: () => bankApi.statement(account),
  });
  const entries = useQuery({
    queryKey: ["ledger", "bank", "entries", { account }],
    queryFn: () => bankApi.entries(account),
  });
  /** Entered already, but not in the books before it is approved: entering it again would book it twice. */
  const waiting = (line: StatementLine) =>
    entries.data?.find((e) => e.status === "Pending" && amountOn(e, account) === line.amount);
  const matched = statement.data?.filter((l) => l.matchedJournalLineId && l.lineDate <= r.asOf) ?? [];
  const open = r.unmatchedStatementLines.length + r.unmatchedBookLines.length;
  const candidates = (line: StatementLine) =>
    r.unmatchedBookLines.filter((b) => !b.matched && b.amount === line.amount);

  const actions = (buttons: Column<StatementLine>["cell"]): Column<StatementLine>[] =>
    canEdit ? [{ id: "actions", header: msg("common.action"), enableSorting: false, cell: buttons }] : [];
  const lineColumns: Column<StatementLine>[] = [
    { accessorKey: "description", header: msg("ledger.journal.description"), meta: { primary: true } },
    { ...dateColumn, accessorKey: "lineDate", cell: ({ row }) => formatDate(row.original.lineDate) },
    { accessorKey: "reference", header: msg("ledger.journal.reference") },
    amountColumn(),
  ];

  return (
    <div className="space-y-8">
      <Card>
        <CardBody className="space-y-4">
          <Facts
            items={[
              { label: msg("bank.statementBalance"), value: formatMoney(r.statementBalance) },
              { label: msg("bank.plusBooks"), value: formatMoney(r.unmatchedBookTotal) },
              { label: msg("bank.lessStatement"), value: formatMoney(r.unmatchedStatementTotal) },
              { label: msg("bank.bookBalance"), value: formatMoney(r.bookBalance) },
            ]}
          />
          {r.difference !== 0 ? (
            <Alert tone="danger">{msg("bank.difference", { amount: formatMoney(r.difference) })}</Alert>
          ) : open > 0 ? (
            <Alert>{msg("bank.explained", { count: open })}</Alert>
          ) : (
            <Alert tone="success">{msg("bank.reconciled", { date: formatDate(r.asOf) })}</Alert>
          )}
        </CardBody>
      </Card>

      <Section title={msg("bank.onlyStatement")}>
        <DataTable
          label={msg("bank.onlyStatement")}
          columns={[
            ...lineColumns,
            ...actions(({ row: { original: line } }) => {
              if (line.matchedJournalLineId) return <Badge>{msg("bank.matchedLater")}</Badge>;
              const fits = candidates(line).length > 0;
              const entry = fits ? undefined : waiting(line);
              if (entry) {
                return (
                  <TextLink asChild>
                    <ScreenLink href={`/ledger/bank/entries/${entry.id}`}>
                      {msg("bank.waiting", { number: entry.number })}
                    </ScreenLink>
                  </TextLink>
                );
              }
              return (
                <span className="flex items-center justify-end gap-1 md:justify-start">
                  <Button
                    size="sm"
                    variant={fits ? "soft" : "secondary"}
                    onClick={() => setDoing({ what: fits ? "match" : "book", line })}
                  >
                    {msg(fits ? "bank.match" : "bank.book")}
                  </Button>
                  <Button
                    size="icon"
                    variant="ghost"
                    aria-label={msg("bank.removeLine", { line: line.description })}
                    onClick={() => setDoing({ what: "remove", line })}
                  >
                    <Trash2 />
                  </Button>
                </span>
              );
            }),
          ]}
          rows={r.unmatchedStatementLines}
          rowId={(l) => l.id}
          searchable={r.unmatchedStatementLines.length > 10}
          empty={<EmptyState title={msg("bank.onlyStatement.none")} />}
        />
      </Section>

      <Section title={msg("bank.onlyBooks")}>
        <DataTable
          label={msg("bank.onlyBooks")}
          columns={bookColumns}
          rows={r.unmatchedBookLines}
          rowId={(b) => b.journalLineId}
          searchable={r.unmatchedBookLines.length > 10}
          empty={<EmptyState title={msg("bank.onlyBooks.none")} />}
        />
      </Section>

      {matched.length > 0 && (
        <Section title={msg("bank.matchedLines")}>
          <DataTable
            label={msg("bank.matchedLines")}
            columns={[
              ...lineColumns,
              ...actions(({ row }) => (
                <Button
                  size="sm"
                  variant="ghost"
                  onClick={() => setDoing({ what: "unmatch", line: row.original })}
                >
                  {msg("bank.unmatch")}
                </Button>
              )),
            ]}
            rows={matched}
            rowId={(l) => l.id}
            searchable={matched.length > 10}
            pageSize={10}
          />
        </Section>
      )}

      {doing?.what === "match" && (
        <MatchDialog line={doing.line} candidates={candidates(doing.line)} onClose={close} />
      )}
      {doing?.what === "book" && <BookDialog account={account} line={doing.line} onClose={close} />}
      {doing?.what === "remove" && (
        <ActionDialog
          open
          danger
          onClose={close}
          title={msg("bank.removeTitle")}
          description={msg("bank.removeBody", { line: describe(doing.line) })}
          submitLabel={msg("bank.remove")}
          action={() => bankApi.removeStatementLine(doing.line.id)}
          refresh={[["ledger", "bank"]]}
        />
      )}
      {doing?.what === "unmatch" && (
        <ActionDialog
          open
          onClose={close}
          title={msg("bank.unmatchTitle")}
          description={msg("bank.unmatchBody", { line: describe(doing.line) })}
          submitLabel={msg("bank.unmatch")}
          action={() => bankApi.unmatch(doing.line.id)}
          refresh={[["ledger", "bank"]]}
        />
      )}
    </div>
  );
}

const describe = (l: StatementLine) =>
  `${formatDate(l.lineDate)}, ${l.description}, ${formatMoney(l.amount)}`;

const dateColumn = { header: msg("ledger.journal.date") };
const amountColumn = <T extends { amount: number }>(): Column<T> => ({
  id: "amount",
  accessorFn: (row) => row.amount,
  header: msg("doc.amount"),
  meta: { numeric: true },
  cell: ({ row }) => formatMoney(row.original.amount),
});
const bookColumns: Column<BookLine>[] = [
  {
    accessorKey: "description",
    header: msg("ledger.journal.description"),
    meta: { primary: true },
    cell: ({ row }) => (
      <span className="inline-flex flex-wrap items-center gap-2">
        {row.original.description}
        {row.original.matched && <Badge>{msg("bank.matchedLater")}</Badge>}
      </span>
    ),
  },
  { ...dateColumn, accessorKey: "entryDate", cell: ({ row }) => formatDate(row.original.entryDate) },
  { accessorKey: "journalNumber", header: msg("ledger.journal.one") },
  amountColumn(),
];

const daysApart = (a: string, b: string) => Math.abs(Date.parse(a) - Date.parse(b));

function MatchDialog({
  line,
  candidates,
  onClose,
}: {
  line: StatementLine;
  candidates: BookLine[];
  onClose: () => void;
}) {
  const nearest = [...candidates].sort(
    (a, b) => daysApart(a.entryDate, line.lineDate) - daysApart(b.entryDate, line.lineDate),
  );
  const [journalLineId, setJournalLineId] = useState(nearest[0]?.journalLineId ?? "");
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("bank.matchTitle")}
      description={describe(line)}
      submitLabel={msg("bank.match")}
      action={() => bankApi.match(line.id, journalLineId)}
      refresh={[["ledger", "bank"]]}
      onDone={() => toast.success(msg("bank.matched"))}
    >
      <Field label={msg("bank.matchWith")} hint={msg("bank.matchHint")} required>
        <Select value={journalLineId} onChange={(e) => setJournalLineId(e.target.value)}>
          {nearest.map((b) => (
            <option key={b.journalLineId} value={b.journalLineId}>
              {formatDate(b.entryDate)}, {b.description} ({msg("ledger.journal.one")} {b.journalNumber})
            </option>
          ))}
        </Select>
      </Field>
    </ActionDialog>
  );
}

/** Enters what the bank did and we did not know yet: charges, interest, a direct deposit. */
function BookDialog({
  account,
  line,
  onClose,
}: {
  account: string;
  line: StatementLine;
  onClose: () => void;
}) {
  const [draft, setDraft] = useState<EntryDraft>(() => ({
    ...blankEntry(),
    kind: line.amount > 0 ? "Receipt" : "Payment",
    bankAccountCode: account,
    entryDate: line.lineDate,
    amount: String(Math.abs(line.amount)),
    description: line.description,
    reference: line.reference ?? "",
  }));
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("bank.bookTitle")}
      description={describe(line)}
      submitLabel={msg("bank.saveEntry")}
      action={() => bankApi.createEntry(entryRequest(draft))}
      refresh={[["ledger"]]}
      onDone={(saved) =>
        toast.success(
          msg(saved.status === "Pending" ? "bank.bookedPending" : "bank.booked", { number: saved.number }),
        )
      }
    >
      <Alert>{msg("bank.bookHint")}</Alert>
      <EntryFields fromStatement value={draft} onChange={(patch) => setDraft((d) => ({ ...d, ...patch }))} />
    </ActionDialog>
  );
}
