"use client";

import { useQuery } from "@tanstack/react-query";
import { useEffect, useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { EmailButton } from "@/components/documents/email";
import { PreviewButton } from "@/components/documents/preview";
import { useAccounts } from "@/components/ledger/pickers";
import { type Side, useParties } from "@/components/ledger/trade";
import { QueryState } from "@/components/query-state";
import {
  Badge,
  Button,
  Card,
  CardBody,
  DataTable,
  EmptyState,
  Facts,
  PageHeader,
  Section,
  toast,
} from "@/components/ui";
import { useCan, useScreenTab, useWorkspace } from "@/components/workspace/workspace";
import type { Party } from "@/lib/api/ledger/trade";
import { formatMoney } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { CreditsTable } from "./credits-table";
import { statementPaper } from "./papers";
import { PartyDialog } from "./party-dialog";
import { documentColumns, noteColumns, refundColumns, settlementColumns } from "./shared";

export function PartyScreen({ side }: { side: Side }) {
  const code = useScreenTab().params.code ?? "";
  const parties = useParties(side);
  return (
    <QueryState query={parties}>
      {(all) => {
        const party = all.find((c) => c.code === code);
        if (party) return <PartyPage side={side} party={party} />;
        return (
          <Card>
            <EmptyState title={msg(`${side.key}.partyUnknown`, { code })} />
          </Card>
        );
      }}
    </QueryState>
  );
}

function PartyPage({ side, party }: { side: Side; party: Party }) {
  const { code, name, isActive } = party;
  const { setTitle } = useScreenTab();
  const { open } = useWorkspace();
  useEffect(() => setTitle(name), [setTitle, name]);
  const canEdit = useCan(`fin.${side.key}.edit`);
  const [dialog, setDialog] = useState<"edit" | "active" | null>(null);
  const { data: accounts = [] } = useAccounts();
  const account = accounts.find((a) => a.code === party.accountCode);
  const documents = useQuery({
    queryKey: ["ledger", side.key, "documents", { party: code }],
    queryFn: () => side.api.documents({ party: code }),
  });
  // On its own: the list above stops at the newest 1000, and what is owed must count every unpaid one.
  const unpaid = useQuery({
    queryKey: ["ledger", side.key, "documents", { party: code, openOnly: true }],
    queryFn: () => side.api.documents({ party: code, openOnly: true }),
  });
  const settlements = useQuery({
    queryKey: ["ledger", side.key, "settlements", { party: code }],
    queryFn: () => side.api.settlements(code),
  });
  const notes = useQuery({
    queryKey: ["ledger", side.key, "notes", { party: code }],
    queryFn: () => side.api.notes(code),
  });
  const refunds = useQuery({
    queryKey: ["ledger", side.key, "refunds", { party: code }],
    queryFn: () => side.api.refunds(code),
  });
  const { data: credits = [] } = useQuery({
    queryKey: ["ledger", side.key, "credits", { party: code }],
    queryFn: () => side.api.credits(code),
  });
  const creditLeft = credits.reduce((sum, c) => sum + c.available, 0);
  const owed = unpaid.data?.reduce((sum, i) => sum + i.outstanding, 0);
  const close = () => setDialog(null);
  // The backend sends the newest 1000 of each: with more than that a running balance would be wrong.
  const lists = [documents.data, settlements.data, notes.data, refunds.data];
  const all =
    documents.data &&
    settlements.data &&
    notes.data &&
    refunds.data &&
    lists.every((l) => l && l.length < 1000)
      ? {
          documents: documents.data,
          settlements: settlements.data,
          notes: notes.data,
          refunds: refunds.data,
        }
      : null;

  return (
    <>
      <PageHeader
        title={
          <span className="flex items-center gap-3">
            {name}
            {!isActive && <Badge>{msg("common.inactive")}</Badge>}
          </span>
        }
        description={code}
        actions={
          <>
            {all && (
              <PreviewButton label={msg("file.statement")} of={() => statementPaper(side, party, all)} />
            )}
            {all && side.key === "ar" && (
              <EmailButton
                of={() => statementPaper(side, party, all)}
                to={async () => party.email}
                name={name}
                mark={null}
              />
            )}
            {canEdit && (
              <>
                <Button variant="secondary" onClick={() => setDialog("active")}>
                  {msg(isActive ? "common.deactivate" : "common.activate")}
                </Button>
                <Button variant="secondary" onClick={() => setDialog("edit")}>
                  {msg("common.edit")}
                </Button>
              </>
            )}
          </>
        }
      />
      <div className="space-y-8">
        <Card>
          <CardBody>
            <Facts
              items={[
                {
                  label: msg(`${side.key}.balance`),
                  value: owed !== undefined && `${formatMoney(owed)} ${party.currencyCode}`,
                },
                {
                  label: msg("credit.left"),
                  value: creditLeft > 0 && `${formatMoney(creditLeft)} ${party.currencyCode}`,
                },
                {
                  label: msg("party.creditLimit"),
                  value:
                    side.hasCreditLimit &&
                    (party.creditLimit === null ? msg("party.noLimit") : formatMoney(party.creditLimit)),
                },
                { label: msg("party.terms"), value: msg("party.days", { days: party.paymentTermsDays }) },
                { label: msg("party.taxNumber"), value: party.taxNumber },
                { label: msg("org.email"), value: party.email },
                {
                  label: msg(`${side.key}.controlAccount`),
                  value: `${party.accountCode} ${account?.name ?? ""}`,
                },
              ]}
            />
          </CardBody>
        </Card>
        {credits.length > 0 && (
          <Section title={msg("credit.left")}>
            <CreditsTable side={side} credits={credits} />
          </Section>
        )}
        <Section title={msg(side.titles.documents)}>
          <QueryState query={documents}>
            {(rows) => (
              <DataTable
                label={msg(side.titles.documents)}
                columns={documentColumns(side)}
                rows={rows}
                rowId={(i) => i.id}
                onRowClick={(i) => open(`${side.paths.documents}/${i.id}`)}
                searchable={rows.length > 10}
                pageSize={10}
                empty={<EmptyState title={msg(`${side.key}.documents.empty`)} />}
              />
            )}
          </QueryState>
        </Section>
        <Section title={msg(side.titles.settlements)}>
          <QueryState query={settlements}>
            {(rows) => (
              <DataTable
                label={msg(side.titles.settlements)}
                columns={settlementColumns(side)}
                rows={rows}
                rowId={(r) => r.id}
                onRowClick={(r) => open(`${side.paths.settlements}/${r.id}`)}
                searchable={rows.length > 10}
                pageSize={10}
                empty={<EmptyState title={msg(`${side.key}.settlements.empty`)} />}
              />
            )}
          </QueryState>
        </Section>
        {!!notes.data?.length && (
          <Section title={msg(side.titles.notes)}>
            <DataTable
              label={msg(side.titles.notes)}
              columns={noteColumns(side)}
              rows={notes.data}
              rowId={(n) => n.id}
              onRowClick={(n) => open(`${side.paths.notes}/${n.id}`)}
              searchable={notes.data.length > 10}
              pageSize={10}
            />
          </Section>
        )}
        {!!refunds.data?.length && (
          <Section title={msg(`${side.key}.refunds`)}>
            <DataTable
              label={msg(`${side.key}.refunds`)}
              columns={refundColumns(side)}
              rows={refunds.data}
              rowId={(r) => r.id}
              onRowClick={(r) => open(`${side.paths.refunds}/${r.id}`)}
              searchable={refunds.data.length > 10}
              pageSize={10}
            />
          </Section>
        )}
      </div>
      {dialog === "edit" && <PartyDialog side={side} party={party} onClose={close} />}
      {dialog === "active" && (
        <ActionDialog
          open
          onClose={close}
          title={msg(isActive ? "party.deactivateTitle" : "party.activateTitle", { name })}
          description={msg(`${side.key}.${isActive ? "deactivateBody" : "activateBody"}`)}
          submitLabel={msg(isActive ? "common.deactivate" : "common.activate")}
          action={() => side.api.setPartyActive(code, !isActive)}
          refresh={[["ledger", side.key, "parties"]]}
          onDone={() => toast.success(msg("party.saved", { name }))}
        />
      )}
    </>
  );
}
