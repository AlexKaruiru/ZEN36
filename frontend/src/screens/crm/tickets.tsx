"use client";

import { useQuery } from "@tanstack/react-query";
import { Plus } from "lucide-react";
import { useState } from "react";
import { QueryState } from "@/components/query-state";
import { Button, PageHeader } from "@/components/ui";
import { ViewSelect } from "@/components/view-select";
import { useCan, useWorkspace } from "@/components/workspace/workspace";
import { crmApi, type Ticket } from "@/lib/api/crm/crm";
import { msg } from "@/lib/i18n/msg";
import { same } from "@/lib/text";
import { isOpenTicket, paths } from "./shared";
import { TicketDialog } from "./ticket-dialogs";
import { TicketTable } from "./ticket-table";

const views = {
  open: isOpenTicket,
  mine: (t: Ticket, me: string) => isOpenTicket(t) && same(t.assignedTo, me),
  free: (t: Ticket) => isOpenTicket(t) && !t.assignedTo,
  late: (t: Ticket) => isOpenTicket(t) && t.overdue,
  resolved: (t: Ticket) => t.status === "Resolved",
  closed: (t: Ticket) => t.status === "Closed",
  all: () => true,
};
type View = keyof typeof views;

export default function TicketsScreen() {
  const { open, userName } = useWorkspace();
  const canManage = useCan("crm.tickets.manage");
  const [view, setView] = useState<View>("open");
  const [adding, setAdding] = useState(false);
  const tickets = useQuery({ queryKey: ["crm", "tickets"], queryFn: () => crmApi.tickets() });
  return (
    <>
      <PageHeader
        title={msg("menu.crm.tickets")}
        description={msg("crm.tickets.intro")}
        actions={
          canManage && (
            <Button onClick={() => setAdding(true)}>
              <Plus aria-hidden />
              {msg("crm.ticket.new")}
            </Button>
          )
        }
      />
      <QueryState query={tickets}>
        {(all) => (
          <TicketTable
            rows={all.filter((t) => views[view](t, userName))}
            toolbar={
              <ViewSelect
                views={Object.keys(views) as View[]}
                text={(v) => msg(`crm.tickets.view.${v}`)}
                value={view}
                onChange={setView}
              />
            }
            empty={msg(all.length ? "records.noneInView" : "crm.tickets.empty")}
          />
        )}
      </QueryState>
      {adding && (
        <TicketDialog onClose={() => setAdding(false)} onSaved={(t) => open(`${paths.tickets}/${t.id}`)} />
      )}
    </>
  );
}
