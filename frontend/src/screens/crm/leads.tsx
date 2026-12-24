"use client";

import { Plus } from "lucide-react";
import { useState } from "react";
import { QueryState } from "@/components/query-state";
import { Button, type Column, DataTable, EmptyState, PageHeader } from "@/components/ui";
import { ViewSelect } from "@/components/view-select";
import { useCan, useWorkspace } from "@/components/workspace/workspace";
import type { Lead } from "@/lib/api/crm/crm";
import { formatDateTime, formatMoney } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { same } from "@/lib/text";
import { LeadDialog } from "./lead-dialogs";
import { isOpenLead, LeadBadge, paths, useLeads } from "./shared";

const columns: Column<Lead>[] = [
  { accessorKey: "fullName", header: msg("crm.person"), meta: { primary: true } },
  { accessorKey: "company", header: msg("crm.company") },
  { accessorKey: "number", header: msg("ledger.col.number") },
  { accessorKey: "source", header: msg("crm.source") },
  { accessorKey: "owner", header: msg("crm.owner") },
  {
    accessorKey: "estimatedValue",
    header: msg("crm.lead.value"),
    meta: { numeric: true },
    cell: ({ row }) => row.original.estimatedValue != null && formatMoney(row.original.estimatedValue),
  },
  {
    accessorKey: "createdAt",
    header: msg("crm.received"),
    enableGlobalFilter: false,
    cell: ({ row }) => formatDateTime(row.original.createdAt),
  },
  {
    accessorKey: "status",
    header: msg("ledger.col.status"),
    enableGlobalFilter: false,
    cell: ({ row }) => <LeadBadge status={row.original.status} />,
  },
];

const views = {
  open: isOpenLead,
  mine: (l: Lead, me: string) => isOpenLead(l) && same(l.owner, me),
  free: (l: Lead) => isOpenLead(l) && !l.owner,
  converted: (l: Lead) => l.status === "Converted",
  disqualified: (l: Lead) => l.status === "Disqualified",
  all: () => true,
};
type View = keyof typeof views;

export default function LeadsScreen() {
  const { open, userName } = useWorkspace();
  const canManage = useCan("crm.leads.manage");
  const leads = useLeads();
  const [view, setView] = useState<View>("open");
  const [adding, setAdding] = useState(false);
  return (
    <>
      <PageHeader
        title={msg("menu.crm.leads")}
        description={msg("crm.leads.intro")}
        actions={
          canManage && (
            <Button onClick={() => setAdding(true)}>
              <Plus aria-hidden />
              {msg("crm.lead.new")}
            </Button>
          )
        }
      />
      <QueryState query={leads}>
        {(all) => (
          <DataTable
            label={msg("menu.crm.leads")}
            columns={columns}
            rows={all.filter((l) => views[view](l, userName))}
            rowId={(l) => l.id}
            onRowClick={(l) => open(`${paths.leads}/${l.id}`)}
            toolbar={
              <ViewSelect
                views={Object.keys(views) as View[]}
                text={(v) => msg(`crm.leads.view.${v}`)}
                value={view}
                onChange={setView}
              />
            }
            empty={<EmptyState title={msg(all.length ? "records.noneInView" : "crm.leads.empty")} />}
          />
        )}
      </QueryState>
      {adding && (
        <LeadDialog onClose={() => setAdding(false)} onSaved={(l) => open(`${paths.leads}/${l.id}`)} />
      )}
    </>
  );
}
