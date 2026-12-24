"use client";

import { Plus } from "lucide-react";
import { useState } from "react";
import { QueryState } from "@/components/query-state";
import { Button, type Column, DataTable, EmptyState, PageHeader } from "@/components/ui";
import { ViewSelect } from "@/components/view-select";
import { useCan, useWorkspace } from "@/components/workspace/workspace";
import type { CrmAccount } from "@/lib/api/crm/crm";
import { msg } from "@/lib/i18n/msg";
import { same } from "@/lib/text";
import { AccountDialog } from "./account-dialogs";
import { paths, useAccounts } from "./shared";

const columns: Column<CrmAccount>[] = [
  { accessorKey: "name", header: msg("ledger.col.name"), meta: { primary: true } },
  { accessorKey: "industry", header: msg("crm.industry") },
  { accessorKey: "phone", header: msg("org.phone") },
  { accessorKey: "email", header: msg("org.email") },
  { accessorKey: "owner", header: msg("crm.owner") },
  { accessorKey: "customerCode", header: msg("crm.customer") },
];

const views = {
  all: () => true,
  mine: (a: CrmAccount, me: string) => same(a.owner, me),
  customers: (a: CrmAccount) => Boolean(a.customerCode),
  prospects: (a: CrmAccount) => !a.customerCode,
};
type View = keyof typeof views;

export default function CrmAccountsScreen() {
  const { open, userName } = useWorkspace();
  const canManage = useCan("crm.accounts.manage");
  const accounts = useAccounts();
  const [view, setView] = useState<View>("all");
  const [adding, setAdding] = useState(false);
  return (
    <>
      <PageHeader
        title={msg("menu.crm.accounts")}
        description={msg("crm.accounts.intro")}
        actions={
          canManage && (
            <Button onClick={() => setAdding(true)}>
              <Plus aria-hidden />
              {msg("crm.account.new")}
            </Button>
          )
        }
      />
      <QueryState query={accounts}>
        {(all) => (
          <DataTable
            label={msg("menu.crm.accounts")}
            columns={columns}
            rows={all.filter((a) => views[view](a, userName))}
            rowId={(a) => a.id}
            onRowClick={(a) => open(`${paths.accounts}/${a.id}`)}
            toolbar={
              <ViewSelect
                views={Object.keys(views) as View[]}
                text={(v) => msg(`crm.accounts.view.${v}`)}
                value={view}
                onChange={setView}
              />
            }
            empty={<EmptyState title={msg(all.length ? "records.noneInView" : "crm.accounts.empty")} />}
          />
        )}
      </QueryState>
      {adding && (
        <AccountDialog onClose={() => setAdding(false)} onSaved={(a) => open(`${paths.accounts}/${a.id}`)} />
      )}
    </>
  );
}
