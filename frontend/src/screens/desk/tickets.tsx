"use client";

import { useQuery } from "@tanstack/react-query";
import { Plus } from "lucide-react";
import { useState } from "react";
import { QueryState } from "@/components/query-state";
import { Alert, Button, type Column, DataTable, EmptyState, PageHeader } from "@/components/ui";
import { ViewSelect } from "@/components/view-select";
import { useCan, useWorkspace } from "@/components/workspace/workspace";
import { deskApi, type StaffTicketRow } from "@/lib/api/desk/desk";
import { formatDateTime } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { same } from "@/lib/text";
import { isOpen, SeverityBadge, TicketState, ticketsPath } from "./shared";
import { TicketDialog } from "./ticket-dialogs";

const views = {
  open: (t: StaffTicketRow) => isOpen(t) || t.status === "Testing",
  // In testing it is the tester's.
  mine: (t: StaffTicketRow, me: string) => views.open(t) && same(t.assignedTo, me),
  made: (t: StaffTicketRow, me: string) => t.status !== "Closed" && same(t.createdBy, me),
  free: (t: StaffTicketRow) => isOpen(t) && !t.assignedTo,
  late: (t: StaffTicketRow) => isOpen(t) && t.late,
  testing: (t: StaffTicketRow) => t.status === "Testing",
  resolved: (t: StaffTicketRow) => t.status === "Resolved",
  all: () => true,
};
type View = keyof typeof views;

const limit = 1000;

const columns: Column<StaffTicketRow>[] = [
  { accessorKey: "title", header: msg("desk.title"), meta: { primary: true } },
  { accessorKey: "number", header: msg("ledger.col.number") },
  { accessorKey: "category", header: msg("desk.category") },
  { accessorKey: "createdBy", header: msg("desk.madeBy") },
  { accessorKey: "assignedTo", header: msg("desk.assignedTo") },
  {
    accessorKey: "dueAt",
    header: msg("desk.dueAt"),
    enableGlobalFilter: false,
    cell: ({ row }) => formatDateTime(row.original.dueAt),
  },
  {
    accessorKey: "severity",
    header: msg("desk.severity"),
    enableGlobalFilter: false,
    cell: ({ row }) => <SeverityBadge severity={row.original.severity} />,
  },
  {
    accessorKey: "stage",
    header: msg("ledger.col.status"),
    enableGlobalFilter: false,
    cell: ({ row }) => <TicketState {...row.original} />,
  },
];

export default function StaffTicketsScreen() {
  const { open, userName } = useWorkspace();
  const seesAll = useCan("desk.tickets.manage_all");
  const [view, setView] = useState<View>("open");
  const [adding, setAdding] = useState(false);
  const withClosed = view === "all";
  const tickets = useQuery({
    queryKey: ["desk", "tickets", withClosed],
    queryFn: () => deskApi.tickets(withClosed),
  });
  return (
    <>
      <PageHeader
        title={msg("menu.desk.tickets")}
        description={msg(seesAll ? "desk.tickets.introAll" : "desk.tickets.intro")}
        actions={
          <Button onClick={() => setAdding(true)}>
            <Plus aria-hidden />
            {msg("desk.new")}
          </Button>
        }
      />
      <QueryState query={tickets}>
        {(all) => (
          <>
            {all.length >= limit && <Alert>{msg("desk.tickets.most")}</Alert>}
            <DataTable
              label={msg("menu.desk.tickets")}
              columns={columns}
              rows={all.filter((t) => views[view](t, userName))}
              rowId={(t) => t.id}
              onRowClick={(t) => open(`${ticketsPath}/${t.id}`)}
              toolbar={
                <ViewSelect
                  views={Object.keys(views) as View[]}
                  text={(v) => msg(`desk.view.${v}`)}
                  value={view}
                  onChange={setView}
                />
              }
              empty={<EmptyState title={msg(all.length ? "records.noneInView" : "desk.tickets.empty")} />}
            />
          </>
        )}
      </QueryState>
      {adding && (
        <TicketDialog onClose={() => setAdding(false)} onSaved={(t) => open(`${ticketsPath}/${t.id}`)} />
      )}
    </>
  );
}
