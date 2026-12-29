"use client";

import { useQuery, useQueryClient } from "@tanstack/react-query";
import { useEffect } from "react";
import { ApprovalActions, approvalFacts } from "@/components/approval-actions";
import { CorrectButton } from "@/components/documents/correct";
import { EmailButton } from "@/components/documents/email";
import { PreviewButton } from "@/components/documents/preview";
import { CreditActions, CreditUses } from "@/components/ledger/credits";
import { JournalLink } from "@/components/ledger/links";
import { useAccounts } from "@/components/ledger/pickers";
import { PartyLink, type Side, useParties } from "@/components/ledger/trade";
import { QueryState } from "@/components/query-state";
import {
  Card,
  CardBody,
  type Column,
  DataTable,
  EmptyState,
  Facts,
  PageHeader,
  StatusBadge,
} from "@/components/ui";
import { useScreenTab, useWorkspace } from "@/components/workspace/workspace";
import type { Settlement } from "@/lib/api/ledger/trade";
import { markOf } from "@/lib/documents/approval";
import { formatDate, formatMoney } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { settlementPaper } from "./papers";

export function SettlementScreen({ side }: { side: Side }) {
  const id = useScreenTab().params.id ?? "";
  const settlement = useQuery({
    queryKey: ["ledger", side.key, "settlement", id],
    queryFn: () => side.api.settlement(id),
  });
  return <QueryState query={settlement}>{(r) => <SettlementPage side={side} settlement={r} />}</QueryState>;
}

function SettlementPage({ side, settlement }: { side: Side; settlement: Settlement }) {
  const { setTitle } = useScreenTab();
  const { open } = useWorkspace();
  useEffect(() => setTitle(settlement.number), [setTitle, settlement.number]);
  const { data: accounts = [] } = useAccounts();
  const { data: parties = [] } = useParties(side);
  const ofParty = {
    queryKey: ["ledger", side.key, "documents", { party: settlement.partyCode }],
    queryFn: () => side.api.documents({ party: settlement.partyCode }),
  };
  const { data: documents = [] } = useQuery(ofParty);
  const queries = useQueryClient();
  const byId = new Map(documents.map((i) => [i.id, i]));
  const bank = accounts.find((a) => a.code === settlement.bankAccountCode);

  const party = parties.find((p) => p.code === settlement.partyCode);
  const asPaper = async () => {
    const all = await queries.ensureQueryData(ofParty); // it names what was paid
    return settlementPaper(side, settlement, new Map(all.map((d) => [d.id, d])), party);
  };

  const columns: Column<Settlement["allocations"][number]>[] = [
    {
      id: "document",
      accessorFn: (a) => byId.get(a.documentId)?.number ?? "…",
      header: msg(`${side.key}.document`),
      meta: { primary: true },
    },
    {
      id: "description",
      accessorFn: (a) => byId.get(a.documentId)?.description,
      header: msg("ledger.journal.description"),
    },
    {
      accessorKey: "amount",
      header: msg(`${side.key}.settled`),
      meta: { numeric: true },
      cell: ({ row }) => formatMoney(row.original.amount),
    },
  ];

  return (
    <>
      <PageHeader
        title={
          <span className="flex items-center gap-3">
            {settlement.number}
            <StatusBadge status={settlement.status} />
          </span>
        }
        actions={
          <>
            <PreviewButton of={asPaper} />
            {side.key === "ar" && (
              <EmailButton
                of={asPaper}
                to={async () => party?.email}
                name={party?.name}
                mark={markOf(settlement)}
              />
            )}
            <CorrectButton
              record={settlement}
              permission={`fin.${side.key}.edit`}
              path={`${side.paths.settlements}/${settlement.id}`}
            />
            {settlement.journalId && (
              <CreditActions
                side={side}
                credit={{ ...settlement, kind: "Settlement", available: settlement.unallocated }}
              />
            )}
            <ApprovalActions
              name={settlement.number}
              record={settlement}
              permission={`fin.${side.key}.approve`}
              effect={msg(`${side.key}.approveSettlementEffect`)}
              approve={(remarks) => side.api.decideSettlement(settlement, "approve", remarks)}
              reject={(remarks) => side.api.decideSettlement(settlement, "reject", remarks)}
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
                  value: <PartyLink side={side} code={settlement.partyCode} />,
                },
                { label: msg("ledger.journal.date"), value: formatDate(settlement.date) },
                {
                  label: msg("doc.amount"),
                  value: `${formatMoney(settlement.amount)} ${settlement.currencyCode}`,
                },
                {
                  label: msg("doc.unallocated"),
                  value: settlement.unallocated > 0 && formatMoney(settlement.unallocated),
                },
                {
                  label: msg(`${side.key}.bank`),
                  value: `${settlement.bankAccountCode} ${bank?.name ?? ""}`,
                },
                { label: msg("ledger.journal.reference"), value: settlement.reference },
                {
                  label: msg("ledger.journal.one"),
                  value: settlement.journalId && <JournalLink id={settlement.journalId} />,
                },
                ...approvalFacts(settlement),
              ]}
            />
          </CardBody>
        </Card>
        <DataTable
          label={msg(`${side.key}.settledDocuments`)}
          columns={columns}
          rows={settlement.allocations}
          rowId={(a) => a.documentId}
          onRowClick={(a) => open(`${side.paths.documents}/${a.documentId}`)}
          searchable={false}
          empty={<EmptyState title={msg(`${side.key}.settledNone`)} />}
        />
        <CreditUses side={side} recordId={settlement.id} />
      </div>
    </>
  );
}
