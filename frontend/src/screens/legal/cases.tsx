"use client";

import { Plus } from "lucide-react";
import { useState } from "react";
import { QueryState } from "@/components/query-state";
import { Button, type Column, DataTable, EmptyState, PageHeader } from "@/components/ui";
import { ViewSelect } from "@/components/view-select";
import { useCan, useWorkspace } from "@/components/workspace/workspace";
import type { LegalCase } from "@/lib/api/legal/legal";
import { formatMoney } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { CaseDialog } from "./case-dialogs";
import { CaseBadge, DueDate, nextStep, paths, useCases } from "./shared";

const views = {
  open: (c: LegalCase) => !c.closedOn,
  closed: (c: LegalCase) => Boolean(c.closedOn),
  all: () => true,
};
type View = keyof typeof views;

const columns: Column<LegalCase>[] = [
  { accessorKey: "title", header: msg("legal.title"), meta: { primary: true } },
  { accessorKey: "number", header: msg("ledger.col.number") },
  { accessorKey: "opposingParty", header: msg("legal.case.opposing") },
  { accessorKey: "forum", header: msg("legal.case.forum") },
  { accessorKey: "courtReference", header: msg("legal.case.reference") },
  {
    accessorKey: "exposure",
    header: msg("legal.case.exposure"),
    enableGlobalFilter: false,
    meta: { numeric: true },
    cell: ({ row }) => typeof row.original.exposure === "number" && formatMoney(row.original.exposure),
  },
  {
    accessorKey: "feesTotal",
    header: msg("legal.case.fees"),
    enableGlobalFilter: false,
    meta: { numeric: true },
    cell: ({ row }) => formatMoney(row.original.feesTotal),
  },
  {
    id: "next",
    accessorFn: (c) => nextStep(c)?.nextActionOn,
    header: msg("legal.case.next"),
    enableGlobalFilter: false,
    cell: ({ row }) => {
      const on = nextStep(row.original)?.nextActionOn;
      return on && <DueDate date={on} />;
    },
  },
  {
    id: "state",
    accessorFn: (c) => (c.closedOn ? 1 : 0),
    header: msg("ledger.col.status"),
    enableGlobalFilter: false,
    cell: ({ row }) => <CaseBadge legalCase={row.original} />,
  },
];

export default function CasesScreen() {
  const { open } = useWorkspace();
  const canManage = useCan("legal.cases.manage");
  const [view, setView] = useState<View>("open");
  const [adding, setAdding] = useState(false);
  const cases = useCases();
  return (
    <>
      <PageHeader
        title={msg("menu.legal.cases")}
        description={msg("legal.cases.intro")}
        actions={
          canManage && (
            <Button onClick={() => setAdding(true)}>
              <Plus aria-hidden />
              {msg("legal.case.new")}
            </Button>
          )
        }
      />
      <QueryState query={cases}>
        {(all) => (
          <DataTable
            label={msg("menu.legal.cases")}
            columns={columns}
            rows={all.filter(views[view])}
            rowId={(c) => c.id}
            onRowClick={(c) => open(`${paths.cases}/${c.id}`)}
            toolbar={
              <ViewSelect
                views={Object.keys(views) as View[]}
                text={(v) => msg(`legal.cases.view.${v}`)}
                value={view}
                onChange={setView}
              />
            }
            empty={<EmptyState title={msg(all.length ? "records.noneInView" : "legal.cases.empty")} />}
          />
        )}
      </QueryState>
      {adding && (
        <CaseDialog onClose={() => setAdding(false)} onSaved={(c) => open(`${paths.cases}/${c.id}`)} />
      )}
    </>
  );
}
