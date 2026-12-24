"use client";

import { Plus } from "lucide-react";
import { useState } from "react";
import { QueryState } from "@/components/query-state";
import { Button, type Column, DataTable, EmptyState, PageHeader } from "@/components/ui";
import { ViewSelect } from "@/components/view-select";
import { useCan, useWorkspace } from "@/components/workspace/workspace";
import type { Obligation } from "@/lib/api/legal/legal";
import { formatDate } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { same } from "@/lib/text";
import { ObligationDialog } from "./obligation-dialogs";
import { DueDate, isLate, ObligationBadge, paths, useObligations } from "./shared";

const views = {
  open: (o: Obligation) => Boolean(o.nextDueDate),
  mine: (o: Obligation, me: string) => Boolean(o.nextDueDate) && same(o.owner, me),
  late: isLate,
  done: (o: Obligation) => !o.nextDueDate,
  all: () => true,
};
type View = keyof typeof views;

const columns: Column<Obligation>[] = [
  { accessorKey: "title", header: msg("legal.title"), meta: { primary: true } },
  { accessorKey: "number", header: msg("ledger.col.number") },
  { accessorKey: "authority", header: msg("legal.obligation.authority") },
  { accessorKey: "owner", header: msg("legal.owner") },
  {
    id: "frequency",
    accessorFn: (o) => msg(`legal.every.${o.frequency}`),
    header: msg("legal.obligation.frequency"),
  },
  {
    accessorKey: "nextDueDate",
    header: msg("legal.obligation.due"),
    enableGlobalFilter: false,
    cell: ({ row }) => row.original.nextDueDate && <DueDate date={row.original.nextDueDate} />,
  },
  {
    id: "last",
    accessorFn: (o) => o.completions.at(-1)?.completedOn,
    header: msg("legal.obligation.last"),
    enableGlobalFilter: false,
    cell: ({ row }) => {
      const last = row.original.completions.at(-1);
      return last && formatDate(last.completedOn);
    },
  },
  {
    id: "state",
    header: msg("ledger.col.status"),
    enableSorting: false,
    cell: ({ row }) => <ObligationBadge obligation={row.original} />,
  },
];

export default function ObligationsScreen() {
  const { open, userName } = useWorkspace();
  const canManage = useCan("legal.obligations.manage");
  const [view, setView] = useState<View>("open");
  const [adding, setAdding] = useState(false);
  const obligations = useObligations();
  return (
    <>
      <PageHeader
        title={msg("menu.legal.obligations")}
        description={msg("legal.obligations.intro")}
        actions={
          canManage && (
            <Button onClick={() => setAdding(true)}>
              <Plus aria-hidden />
              {msg("legal.obligation.new")}
            </Button>
          )
        }
      />
      <QueryState query={obligations}>
        {(all) => (
          <DataTable
            label={msg("menu.legal.obligations")}
            columns={columns}
            rows={all.filter((o) => views[view](o, userName))}
            rowId={(o) => o.id}
            onRowClick={(o) => open(`${paths.obligations}/${o.id}`)}
            toolbar={
              <ViewSelect
                views={Object.keys(views) as View[]}
                text={(v) => msg(`legal.obligations.view.${v}`)}
                value={view}
                onChange={setView}
              />
            }
            empty={<EmptyState title={msg(all.length ? "records.noneInView" : "legal.obligations.empty")} />}
          />
        )}
      </QueryState>
      {adding && (
        <ObligationDialog
          onClose={() => setAdding(false)}
          onSaved={(o) => open(`${paths.obligations}/${o.id}`)}
        />
      )}
    </>
  );
}
