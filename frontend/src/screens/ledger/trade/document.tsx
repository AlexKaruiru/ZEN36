"use client";

import { useQuery } from "@tanstack/react-query";
import { useEffect } from "react";
import { ApprovalActions, approvalFacts } from "@/components/approval-actions";
import { CorrectButton } from "@/components/documents/correct";
import { EmailButton } from "@/components/documents/email";
import { PreviewButton } from "@/components/documents/preview";
import { CreditUses } from "@/components/ledger/credits";
import { Totals } from "@/components/ledger/document-lines";
import { JournalLink } from "@/components/ledger/links";
import { PartyLink, type Side, useParties } from "@/components/ledger/trade";
import { QueryState } from "@/components/query-state";
import { Button, Card, CardBody, Facts, PageHeader } from "@/components/ui";
import { useCan, useScreenTab, useWorkspace } from "@/components/workspace/workspace";
import type { TradeDocument } from "@/lib/api/ledger/trade";
import { markOf } from "@/lib/documents/approval";
import { formatDate, formatMoney } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { LinesTable } from "./lines-table";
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
  const { open } = useWorkspace();
  const canCredit = useCan(`fin.${side.key}.edit`);
  useEffect(() => setTitle(document.number), [setTitle, document.number]);
  const { data: parties = [] } = useParties(side);
  const party = parties.find((p) => p.code === document.partyCode);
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
            {canCredit && document.journalId && document.amountCredited < document.grossTotal && (
              <Button
                variant="secondary"
                onClick={() => open(`${side.paths.documents}/${document.id}/credit`)}
              >
                {msg(`${side.key}.creditDocument`)}
              </Button>
            )}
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
                  label: msg("note.credited"),
                  value: document.amountCredited > 0 && formatMoney(document.amountCredited),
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
        <LinesTable lines={document.lines} />
        <div className="flex justify-end px-4">
          <Totals
            net={document.netTotal}
            tax={document.taxTotal}
            gross={document.grossTotal}
            currency={document.currencyCode}
          />
        </div>
        <CreditUses side={side} recordId={document.id} />
      </div>
    </>
  );
}
