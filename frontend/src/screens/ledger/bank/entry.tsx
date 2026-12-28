"use client";

import { useQuery } from "@tanstack/react-query";
import { useEffect } from "react";
import { ApprovalActions, approvalFacts } from "@/components/approval-actions";
import { CorrectButton } from "@/components/documents/correct";
import { PreviewButton } from "@/components/documents/preview";
import { BankLink, useBankAccounts } from "@/components/ledger/bank";
import { JournalLink } from "@/components/ledger/links";
import { useAccounts } from "@/components/ledger/pickers";
import { QueryState } from "@/components/query-state";
import { Card, CardBody, Facts, PageHeader, StatusBadge } from "@/components/ui";
import { useScreenTab } from "@/components/workspace/workspace";
import { type BankEntry, bankApi } from "@/lib/api/ledger/bank";
import { approvalLines, markOf } from "@/lib/documents/approval";
import type { Doc } from "@/lib/documents/document";
import { formatDate, formatMoney } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";

export default function BankEntryScreen() {
  const id = useScreenTab().params.id ?? "";
  const entry = useQuery({ queryKey: ["ledger", "bank", "entry", id], queryFn: () => bankApi.entry(id) });
  return <QueryState query={entry}>{(e) => <BankEntryPage entry={e} />}</QueryState>;
}

function BankEntryPage({ entry }: { entry: BankEntry }) {
  const { setTitle } = useScreenTab();
  useEffect(() => setTitle(entry.number), [setTitle, entry.number]);
  const { data: accounts = [] } = useAccounts();
  const { data: banks = [] } = useBankAccounts();
  const counter = accounts.find((a) => a.code === entry.counterAccountCode);
  const currency = banks.find((b) => b.code === entry.bankAccountCode)?.currencyCode ?? "";
  const received = entry.kind === "Receipt";
  const nameOf = (code: string) => `${code} ${accounts.find((a) => a.code === code)?.name ?? ""}`.trim();
  const asPaper = (): Doc => ({
    title: msg(`bank.kind.${entry.kind}`),
    number: entry.number,
    mark: markOf(entry),
    facts: [
      { label: msg("ledger.journal.date"), value: entry.entryDate },
      { label: msg(received ? "bank.into" : "bank.from"), value: nameOf(entry.bankAccountCode) },
      {
        label: msg(entry.toBankAccountCode ? "bank.into" : received ? "bank.source" : "bank.purpose"),
        value: nameOf(entry.toBankAccountCode ?? entry.counterAccountCode),
      },
      { label: msg("ledger.journal.reference"), value: entry.reference },
      ...approvalLines(entry),
    ],
    tables: [
      {
        columns: [{ label: msg("ledger.journal.description") }, { label: msg("doc.amount"), kind: "money" }],
        rows: [{ cells: [entry.description, entry.amount] }],
        total: [`${msg("ledger.col.total")} ${currency}`.trim(), entry.amount],
      },
    ],
    sign: [msg("file.approvedBy"), msg("file.receivedBy")],
  });
  return (
    <>
      <PageHeader
        title={
          <span className="flex items-center gap-3">
            {entry.number}
            <StatusBadge status={entry.status} />
          </span>
        }
        description={entry.description}
        actions={
          <>
            <PreviewButton of={asPaper} />
            <CorrectButton
              record={entry}
              permission="fin.bank.edit"
              path={`/ledger/bank/entries/${entry.id}`}
            />
            <ApprovalActions
              name={entry.number}
              record={entry}
              permission="fin.bank.approve"
              effect={msg("bank.approveEffect")}
              approve={(remarks) => bankApi.decideEntry(entry, "approve", remarks)}
              reject={(remarks) => bankApi.decideEntry(entry, "reject", remarks)}
              refresh={[["ledger"]]}
            />
          </>
        }
      />
      <Card>
        <CardBody>
          <Facts
            items={[
              { label: msg("ledger.col.type"), value: msg(`bank.kind.${entry.kind}`) },
              { label: msg("doc.amount"), value: `${formatMoney(entry.amount)} ${currency}` },
              { label: msg("ledger.journal.date"), value: formatDate(entry.entryDate) },
              {
                label: msg(received ? "bank.into" : "bank.from"),
                value: <BankLink code={entry.bankAccountCode} />,
              },
              entry.toBankAccountCode
                ? { label: msg("bank.into"), value: <BankLink code={entry.toBankAccountCode} /> }
                : {
                    label: msg(received ? "bank.source" : "bank.purpose"),
                    value: `${entry.counterAccountCode} ${counter?.name ?? ""}`,
                  },
              { label: msg("ledger.journal.reference"), value: entry.reference },
              {
                label: msg("ledger.journal.one"),
                value: entry.journalId && <JournalLink id={entry.journalId} />,
              },
              ...approvalFacts(entry),
            ]}
          />
        </CardBody>
      </Card>
    </>
  );
}
