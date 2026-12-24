"use client";

import { useQuery } from "@tanstack/react-query";
import { useEffect, useState } from "react";
import { PartyLink, receivables } from "@/components/ledger/trade";
import { QueryState } from "@/components/query-state";
import {
  Button,
  Card,
  CardBody,
  type Column,
  DataTable,
  EmptyState,
  Facts,
  PageHeader,
  Tabs,
} from "@/components/ui";
import { useCan, useScreenTab, useWorkspace } from "@/components/workspace/workspace";
import { type Contact, type CrmAccount, crmApi } from "@/lib/api/crm/crm";
import { msg } from "@/lib/i18n/msg";
import { AccountDialog, ContactDialog } from "./account-dialogs";
import { RecordActivities } from "./activity-table";
import { OpportunityDialog } from "./opportunity-dialogs";
import { OpportunityTable } from "./opportunity-table";
import { paths } from "./shared";
import { TicketDialog } from "./ticket-dialogs";
import { TicketTable } from "./ticket-table";

export default function CrmAccountScreen() {
  const id = useScreenTab().params.id ?? "";
  const account = useQuery({ queryKey: ["crm", "account", id], queryFn: () => crmApi.account(id) });
  return <QueryState query={account}>{(a) => <AccountPage account={a} />}</QueryState>;
}

function AccountPage({ account }: { account: CrmAccount }) {
  const { setTitle } = useScreenTab();
  useEffect(() => setTitle(account.name), [setTitle, account.name]);
  const canManage = useCan("crm.accounts.manage");
  const seesCustomer = useCan("fin.ar.view");
  const [editing, setEditing] = useState(false);
  return (
    <>
      <PageHeader
        title={account.name}
        description={account.industry}
        actions={
          canManage && (
            <Button variant="secondary" onClick={() => setEditing(true)}>
              {msg("common.edit")}
            </Button>
          )
        }
      />
      <div className="space-y-6">
        <Card>
          <CardBody>
            <Facts
              items={[
                { label: msg("org.phone"), value: account.phone },
                { label: msg("org.email"), value: account.email },
                { label: msg("crm.website"), value: account.website },
                { label: msg("crm.owner"), value: account.owner },
                {
                  label: msg("crm.customer"),
                  value: !account.customerCode ? (
                    msg("crm.notCustomer")
                  ) : seesCustomer ? (
                    <PartyLink side={receivables} code={account.customerCode} />
                  ) : (
                    account.customerCode
                  ),
                },
              ]}
            />
          </CardBody>
        </Card>
        <Tabs
          tabs={[
            { id: "contacts", label: msg("crm.contacts"), content: <Contacts account={account} /> },
            {
              id: "opportunities",
              label: msg("menu.crm.opportunities"),
              content: <Opportunities account={account} />,
            },
            {
              id: "activities",
              label: msg("menu.crm.activities"),
              content: <RecordActivities about={{ accountId: account.id }} />,
            },
            { id: "tickets", label: msg("menu.crm.tickets"), content: <Tickets account={account} /> },
          ]}
        />
      </div>
      {editing && <AccountDialog account={account} onClose={() => setEditing(false)} />}
    </>
  );
}

const contactColumns: Column<Contact>[] = [
  { accessorKey: "fullName", header: msg("ledger.col.name"), meta: { primary: true } },
  { accessorKey: "jobTitle", header: msg("crm.jobTitle") },
  { accessorKey: "phone", header: msg("org.phone") },
  { accessorKey: "email", header: msg("org.email") },
];

function Contacts({ account }: { account: CrmAccount }) {
  const canManage = useCan("crm.accounts.manage");
  const [editing, setEditing] = useState<Contact | "new" | null>(null);
  const contacts = useQuery({
    queryKey: ["crm", "contacts", account.id],
    queryFn: () => crmApi.contacts(account.id),
  });
  return (
    <>
      <QueryState query={contacts}>
        {(rows) => (
          <DataTable
            label={msg("crm.contacts")}
            columns={contactColumns}
            rows={rows}
            rowId={(c) => c.id}
            onRowClick={canManage ? setEditing : undefined}
            searchable={rows.length > 10}
            toolbar={
              canManage && (
                <Button variant="secondary" onClick={() => setEditing("new")}>
                  {msg("crm.contact.new")}
                </Button>
              )
            }
            empty={<EmptyState title={msg("crm.contacts.empty")} />}
          />
        )}
      </QueryState>
      {editing && (
        <ContactDialog
          account={account}
          contact={editing === "new" ? undefined : editing}
          onClose={() => setEditing(null)}
        />
      )}
    </>
  );
}

function Opportunities({ account }: { account: CrmAccount }) {
  const { open } = useWorkspace();
  const canManage = useCan("crm.opportunities.manage");
  const seesAll = useCan("crm.opportunities.view_all");
  const [adding, setAdding] = useState(false);
  const opportunities = useQuery({
    queryKey: ["crm", "opportunities", { accountId: account.id }],
    queryFn: () => crmApi.opportunities(account.id),
  });
  return (
    <>
      <QueryState query={opportunities}>
        {(rows) => (
          <OpportunityTable
            rows={rows}
            ofOneAccount
            empty={msg(seesAll ? "crm.opportunities.empty" : "crm.opportunities.emptyOwn")}
            toolbar={
              canManage && (
                <Button variant="secondary" onClick={() => setAdding(true)}>
                  {msg("crm.opportunity.new")}
                </Button>
              )
            }
          />
        )}
      </QueryState>
      {adding && (
        <OpportunityDialog
          accountId={account.id}
          onClose={() => setAdding(false)}
          onSaved={(o) => open(`${paths.opportunities}/${o.id}`)}
        />
      )}
    </>
  );
}

function Tickets({ account }: { account: CrmAccount }) {
  const { open } = useWorkspace();
  const canManage = useCan("crm.tickets.manage");
  const [adding, setAdding] = useState(false);
  const tickets = useQuery({
    queryKey: ["crm", "tickets", { accountId: account.id }],
    queryFn: () => crmApi.tickets(account.id),
  });
  return (
    <>
      <QueryState query={tickets}>
        {(rows) => (
          <TicketTable
            rows={rows}
            ofOneAccount
            toolbar={
              canManage && (
                <Button variant="secondary" onClick={() => setAdding(true)}>
                  {msg("crm.ticket.new")}
                </Button>
              )
            }
          />
        )}
      </QueryState>
      {adding && (
        <TicketDialog
          accountId={account.id}
          onClose={() => setAdding(false)}
          onSaved={(t) => open(`${paths.tickets}/${t.id}`)}
        />
      )}
    </>
  );
}
