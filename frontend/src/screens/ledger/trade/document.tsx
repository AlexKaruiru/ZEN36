"use client";

import { useQuery } from "@tanstack/react-query";
import { useEffect } from "react";
import { ApprovalActions, approvalFacts } from "@/components/approval-actions";
import { CorrectButton } from "@/components/documents/correct";
import { EmailButton } from "@/components/documents/email";
import { PreviewButton } from "@/components/documents/preview";
import { Totals } from "@/components/ledger/document-lines";
import { JournalLink } from "@/components/ledger/links";
import { useAccounts } from "@/components/ledger/pickers";
import { PartyLink, type Side, useParties } from "@/components/ledger/trade";
import { QueryState } from "@/components/query-state";
import { Card, CardBody, type Column, DataTable, Facts, PageHeader } from "@/components/ui";
import { useScreenTab } from "@/components/workspace/workspace";
import type { TradeDocument } from "@/lib/api/ledger/trade";
import { markOf } from "@/lib/documents/approval";
import { formatDate, formatMoney } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { documentPaper } from "./papers";
import { DocumentBadge } from "./shared";

export function DocumentScreen({ side }: { side: Side }) {
  const id = useScreenTab().params.id ?? "";
  const document = useQuery({
    queryKey: ["ledger", side.key, "document", id],
    queryFn: () => side.api.document(id),
  });
  return <QueryState query={document}>{(i) => <DocumentPage side={side} document={i} />}</QueryState>;
}

function DocumentPage({ side, document }: { side: Side; document: TradeDocument }) {
  const { setTitle } = useScreenTab();
  useEffect(() => setTitle(document.number), [setTitle, document.number]);
  const { data: accounts = [] } = useAccounts();
  const { data: parties = [] } = useParties(side);
  const party = parties.find((p) => p.code === document.partyCode);
  const accountNames = new Map(accounts.map((a) => [a.code, a.name]));

  const columns: Column<TradeDocument["lines"][number]>[] = [
    { accessorKey: "description", header: msg("doc.line"), meta: { primary: true } },
    {
      id: "account",
      accessorFn: (l) => `${l.accountCode} ${accountNames.get(l.accountCode) ?? ""}`,
      header: msg("ledger.col.account"),
    },
    { accessorKey: "quantity", header: msg("doc.quantity"), meta: { numeric: true } },
    {
      accessorKey: "unitPrice",
      header: msg("doc.unitPrice"),
      meta: { numeric: true },
      cell: ({ row }) => formatMoney(row.original.unitPrice),
    },
    { accessorKey: "taxCode", header: msg("doc.taxCode") },
    {
      accessorKey: "tax",
      header: msg("doc.tax"),
      meta: { numeric: true },
      cell: ({ row }) => formatMoney(row.original.tax),
    },
    {
      accessorKey: "net",
      header: msg("doc.net"),
      meta: { numeric: true },
      cell: ({ row }) => formatMoney(row.original.net),
    },
  ];

  return (
    <>
      <PageHeader
        title={
          <span className="flex items-center gap-3">
            {document.number}
            <DocumentBadge document={document} />
          </span>
        }
        description={document.description}
        actions={
          <>
            <PreviewButton of={() => documentPaper(side, document, party)} />
            {side.key === "ar" && (
              <EmailButton
                of={() => documentPaper(side, document, party)}
                to={async () => party?.email}
                name={party?.name}
                mark={markOf(document)}
              />
            )}
            <CorrectButton
              record={document}
              permission={`fin.${side.key}.edit`}
              path={`${side.paths.documents}/${document.id}`}
            />
            <ApprovalActions
              name={document.number}
              record={document}
              permission={`fin.${side.key}.approve`}
              effect={msg(`${side.key}.approveDocumentEffect`)}
              approve={(remarks) => side.api.decideDocument(document, "approve", remarks)}
              reject={(remarks) => side.api.decideDocument(document, "reject", remarks)}
              refresh={[["ledger"]]}
            />
          </>
        }
      />
      <div className="space-y-6">
        <Card>
          <CardBody>
            <Facts
              items={[
                {
                  label: msg(`${side.key}.party`),
                  value: <PartyLink side={side} code={document.partyCode} />,
                },
                { label: msg("doc.partyNumber"), value: document.partyNumber },
                { label: msg("ledger.journal.date"), value: formatDate(document.date) },
                { label: msg("doc.due"), value: formatDate(document.dueDate) },
                { label: msg("ledger.journal.reference"), value: document.reference },
                {
                  label: msg("doc.outstanding"),
                  value:
                    document.journalId && `${formatMoney(document.outstanding)} ${document.currencyCode}`,
                },
                {
                  label: msg("doc.rate"),
                  value: document.exchangeRate === 1 ? null : document.exchangeRate,
                },
                {
                  label: msg("ledger.journal.one"),
                  value: document.journalId && <JournalLink id={document.journalId} />,
                },
                ...approvalFacts(document),
              ]}
            />
          </CardBody>
        </Card>
        <DataTable
          label={msg("ledger.journal.lines")}
          columns={columns}
          rows={document.lines}
          rowId={(l) => String(l.lineNo)}
          searchable={false}
          pageSize={100}
        />
        <div className="flex justify-end px-4">
          <Totals
            net={document.netTotal}
            tax={document.taxTotal}
            gross={document.grossTotal}
            currency={document.currencyCode}
          />
        </div>
      </div>
    </>
  );
}
