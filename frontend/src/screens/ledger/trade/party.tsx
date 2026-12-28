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
import { statementPaper } from "./papers";
import { PartyDialog } from "./party-dialog";
import { documentColumns, settlementColumns } from "./shared";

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
  const owed = unpaid.data?.reduce((sum, i) => sum + i.outstanding, 0);
  const close = () => setDialog(null);
  // The backend sends the newest 1000 of each: with more than that a running balance would be wrong.
  const all =
    documents.data && settlements.data && Math.max(documents.data.length, settlements.data.length) < 1000
      ? { documents: documents.data, settlements: settlements.data }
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
              <PreviewButton
                label={msg("file.statement")}
                of={() => statementPaper(side, party, all.documents, all.settlements)}
              />
            )}
            {all && side.key === "ar" && (
              <EmailButton
                of={() => statementPaper(side, party, all.documents, all.settlements)}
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
