"use client";

import { useQuery } from "@tanstack/react-query";
import { useEffect, useState } from "react";
import { ApprovalActions, approvalFacts } from "@/components/approval-actions";
import { PreviewButton } from "@/components/documents/preview";
import { type Credit, RefundDialog } from "@/components/ledger/credits";
import { JournalLink } from "@/components/ledger/links";
import { useAccounts } from "@/components/ledger/pickers";
import { PartyLink, type Side, useParties } from "@/components/ledger/trade";
import { QueryState } from "@/components/query-state";
import { Button, Card, CardBody, Facts, PageHeader, StatusBadge, TextLink } from "@/components/ui";
import { ScreenLink, useCan, useScreenTab } from "@/components/workspace/workspace";
import type { Refund } from "@/lib/api/ledger/trade";
import { formatDate, formatMoney } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { refundPaper } from "./papers";

export function RefundScreen({ side }: { side: Side }) {
  const id = useScreenTab().params.id ?? "";
  const refund = useQuery({
    queryKey: ["ledger", side.key, "refund", id],
    queryFn: () => side.api.refund(id),
  });
  return <QueryState query={refund}>{(r) => <RefundPage side={side} refund={r} />}</QueryState>;
}

function RefundPage({ side, refund }: { side: Side; refund: Refund }) {
  const { setTitle } = useScreenTab();
  useEffect(() => setTitle(refund.number), [setTitle, refund.number]);
  const canEdit = useCan(`fin.${side.key}.edit`);
  const [correcting, setCorrecting] = useState<Credit | null>(null);
  const { data: accounts = [] } = useAccounts();
  const { data: parties = [] } = useParties(side);
  const party = parties.find((p) => p.code === refund.partyCode);
  const bank = accounts.find((a) => a.code === refund.bankAccountCode);
  const waiting = refund.status === "Pending" || refund.status === "Returned";
  const { data: credits } = useQuery({
    queryKey: ["ledger", side.key, "credits", { party: refund.partyCode }],
    queryFn: () => side.api.credits(refund.partyCode),
    enabled: waiting && canEdit,
  });
  // Not in the list any more: all of it was used meanwhile, so nothing can be refunded.
  const left = credits && (credits.find((c) => c.id === refund.sourceId)?.available ?? 0);
  const source = refund.sourceKind === "Note" ? side.paths.notes : side.paths.settlements;

  return (
    <>
      <PageHeader
        title={
          <span className="flex items-center gap-3">
            {refund.number}
            <StatusBadge status={refund.status} />
          </span>
        }
        description={msg(`${side.key}.refund`)}
        actions={
          <>
            <PreviewButton of={() => refundPaper(side, refund, party)} />
            {canEdit && waiting && left !== undefined && (
              <Button
                variant="secondary"
                onClick={() =>
                  setCorrecting({
                    kind: refund.sourceKind,
                    id: refund.sourceId,
                    number: refund.sourceNumber,
                    partyCode: refund.partyCode,
                    currencyCode: refund.currencyCode,
                    available: left,
                  })
                }
              >
                {msg("correct.action")}
              </Button>
            )}
            <ApprovalActions
              name={refund.number}
              record={refund}
              permission={`fin.${side.key}.approve`}
              effect={msg(`${side.key}.approveRefundEffect`)}
              approve={(remarks) => side.api.decideRefund(refund, "approve", remarks)}
              reject={(remarks) => side.api.decideRefund(refund, "reject", remarks)}
              refresh={[["ledger"]]}
            />
          </>
        }
      />
      <Card>
        <CardBody>
          <Facts
            items={[
              {
                label: msg(`${side.key}.party`),
                value: <PartyLink side={side} code={refund.partyCode} />,
              },
              { label: msg("ledger.journal.date"), value: formatDate(refund.date) },
              {
                label: msg("doc.amount"),
                value: `${formatMoney(refund.amount)} ${refund.currencyCode}`,
              },
              {
                label: msg("credit.from"),
                value: (
                  <TextLink asChild>
                    <ScreenLink href={`${source}/${refund.sourceId}`}>{refund.sourceNumber}</ScreenLink>
                  </TextLink>
                ),
              },
              {
                label: msg(`${side.key}.refundBank`),
                value: `${refund.bankAccountCode} ${bank?.name ?? ""}`,
              },
              { label: msg("ledger.journal.reference"), value: refund.reference },
              {
                label: msg("ledger.journal.one"),
                value: refund.journalId && <JournalLink id={refund.journalId} />,
              },
              ...approvalFacts(refund),
            ]}
          />
        </CardBody>
      </Card>
      {correcting && (
        <RefundDialog
          side={side}
          credit={correcting}
          correcting={refund}
          onClose={() => setCorrecting(null)}
        />
      )}
    </>
  );
}
