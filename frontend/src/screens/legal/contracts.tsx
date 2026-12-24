"use client";

import { Plus } from "lucide-react";
import { useState } from "react";
import { QueryState } from "@/components/query-state";
import { Button, type Column, DataTable, EmptyState, PageHeader } from "@/components/ui";
import { ViewSelect } from "@/components/view-select";
import { useCan, useWorkspace } from "@/components/workspace/workspace";
import type { Contract } from "@/lib/api/legal/legal";
import { addDays, formatDate, formatMoney, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { ContractDialog } from "./contract-dialogs";
import { ContractBadge, DueDate, paths, useContracts } from "./shared";

const views = {
  current: (c: Contract) => c.state === "Active" || c.state === "PendingApproval" || c.state === "Expired",
  pending: (c: Contract) => c.state === "PendingApproval",
  /** Their day to give notice is within three months, or past. */
  ending: (c: Contract) =>
    (c.state === "Active" || c.state === "Expired") &&
    Boolean(c.noticeDate && c.noticeDate <= addDays(today(), 90)),
  over: (c: Contract) => c.state === "Terminated" || c.state === "Rejected",
  all: () => true,
};
type View = keyof typeof views;

const columns: Column<Contract>[] = [
  { accessorKey: "title", header: msg("legal.title"), meta: { primary: true } },
  { accessorKey: "number", header: msg("ledger.col.number") },
  { accessorKey: "counterparty", header: msg("legal.counterparty") },
  { accessorKey: "contractType", header: msg("legal.type") },
  { accessorKey: "owner", header: msg("legal.owner") },
  {
    accessorKey: "value",
    header: msg("legal.value"),
    enableGlobalFilter: false,
    meta: { numeric: true },
    cell: ({ row: { original: c } }) =>
      typeof c.value === "number" && `${formatMoney(c.value)} ${c.currencyCode ?? ""}`,
  },
  {
    accessorKey: "endDate",
    header: msg("legal.ends"),
    enableGlobalFilter: false,
    cell: ({ row: { original: c } }) => (c.endDate ? formatDate(c.endDate) : msg("legal.openEnded")),
  },
  {
    accessorKey: "noticeDate",
    header: msg("legal.noticeBy"),
    enableGlobalFilter: false,
    cell: ({ row: { original: c } }) =>
      c.noticeDate && <DueDate date={c.noticeDate} late={c.state === "Active" && c.noticeDate < today()} />,
  },
  {
    accessorKey: "state",
    header: msg("ledger.col.status"),
    enableGlobalFilter: false,
    cell: ({ row }) => <ContractBadge state={row.original.state} />,
  },
];

export default function ContractsScreen() {
  const { open } = useWorkspace();
  const canManage = useCan("legal.contracts.manage");
  const [view, setView] = useState<View>("current");
  const [adding, setAdding] = useState(false);
  const contracts = useContracts();
  return (
    <>
      <PageHeader
        title={msg("menu.legal.contracts")}
        description={msg("legal.contracts.intro")}
        actions={
          canManage && (
            <Button onClick={() => setAdding(true)}>
              <Plus aria-hidden />
              {msg("legal.contract.new")}
            </Button>
          )
        }
      />
      <QueryState query={contracts}>
        {(all) => (
          <DataTable
            label={msg("menu.legal.contracts")}
            columns={columns}
            rows={all.filter(views[view])}
            rowId={(c) => c.id}
            onRowClick={(c) => open(`${paths.contracts}/${c.id}`)}
            toolbar={
              <ViewSelect
                views={Object.keys(views) as View[]}
                text={(v) => msg(`legal.contracts.view.${v}`)}
                value={view}
                onChange={setView}
              />
            }
            empty={<EmptyState title={msg(all.length ? "records.noneInView" : "legal.contracts.empty")} />}
          />
        )}
      </QueryState>
      {adding && (
        <ContractDialog
          onClose={() => setAdding(false)}
          onSaved={(c) => open(`${paths.contracts}/${c.id}`)}
        />
      )}
    </>
  );
}
