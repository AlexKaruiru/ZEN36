"use client";

import { useQuery, useQueryClient } from "@tanstack/react-query";
import { useEffect, useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { ProblemMessage } from "@/components/problem-message";
import { QueryState } from "@/components/query-state";
import {
  Badge,
  Button,
  Card,
  CardBody,
  Checkbox,
  Facts,
  Field,
  PageHeader,
  Section,
  Textarea,
} from "@/components/ui";
import { useSubmit } from "@/components/use-submit";
import { useCan, useScreenTab } from "@/components/workspace/workspace";
import { crmApi, type Ticket } from "@/lib/api/crm/crm";
import { formatDateTime } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { AccountLink, isOpenTicket, PriorityBadge, refresh, TicketBadge } from "./shared";
import { AssignDialog, StepDialog } from "./ticket-dialogs";

export default function TicketScreen() {
  const id = useScreenTab().params.id ?? "";
  const ticket = useQuery({ queryKey: ["crm", "ticket", id], queryFn: () => crmApi.ticket(id) });
  return <QueryState query={ticket}>{(t) => <TicketPage ticket={t} />}</QueryState>;
}

function TicketPage({ ticket }: { ticket: Ticket }) {
  const { setTitle } = useScreenTab();
  useEffect(() => setTitle(ticket.number), [setTitle, ticket.number]);
  const canManage = useCan("crm.tickets.manage");
  const [doing, setDoing] = useState<"assign" | "resolve" | "reopen" | "close" | null>(null);
  const close = () => setDoing(null);
  return (
    <>
      <PageHeader
        title={
          <span className="flex flex-wrap items-center gap-3">
            {ticket.subject}
            <TicketBadge ticket={ticket} />
          </span>
        }
        description={ticket.number}
        actions={
          canManage && (
            <>
              {isOpenTicket(ticket) && (
                <>
                  <Button variant="secondary" onClick={() => setDoing("assign")}>
                    {msg("crm.assign")}
                  </Button>
                  <Button onClick={() => setDoing("resolve")}>{msg("crm.resolve")}</Button>
                </>
              )}
              {ticket.status === "Resolved" && (
                <>
                  <Button variant="secondary" onClick={() => setDoing("reopen")}>
                    {msg("crm.reopen")}
                  </Button>
                  <Button onClick={() => setDoing("close")}>{msg("crm.closeTicket")}</Button>
                </>
              )}
            </>
          )
        }
      />
      <div className="space-y-6">
        <Card>
          <CardBody>
            <Facts
              items={[
                {
                  label: msg("crm.account.one"),
                  value: ticket.accountId && (
                    <AccountLink id={ticket.accountId} name={ticket.accountName ?? ""} />
                  ),
                },
                { label: msg("crm.contact.one"), value: ticket.contactName },
                { label: msg("crm.priority"), value: <PriorityBadge priority={ticket.priority} /> },
                { label: msg("crm.category"), value: ticket.category },
                { label: msg("crm.assignedTo"), value: ticket.assignedTo ?? msg("crm.nobody") },
                { label: msg("crm.openedAt"), value: formatDateTime(ticket.openedAt) },
                { label: msg("crm.resolveBy"), value: formatDateTime(ticket.dueAt) },
                {
                  label: msg("crm.resolvedAt"),
                  value: ticket.resolvedAt && formatDateTime(ticket.resolvedAt),
                },
                {
                  label: msg("crm.description"),
                  value: ticket.description && <Lines text={ticket.description} />,
                  wide: true,
                },
                {
                  label: msg("crm.resolution"),
                  value: ticket.resolution && <Lines text={ticket.resolution} />,
                  wide: true,
                },
              ]}
            />
          </CardBody>
        </Card>
        <Section title={msg("crm.comments")}>
          <div className="space-y-3">
            {ticket.comments.length === 0 && <p className="text-muted">{msg("crm.comments.empty")}</p>}
            <ul className="space-y-3">
              {ticket.comments.map((c) => (
                <li key={`${c.writtenAt} ${c.createdBy}`}>
                  <Card>
                    <CardBody>
                      <p className="mb-1 flex flex-wrap items-center gap-2 text-muted text-sm">
                        <span className="font-medium text-ink">{c.createdBy}</span>
                        {formatDateTime(c.writtenAt)}
                        {c.isInternal && <Badge tone="warning">{msg("crm.internal")}</Badge>}
                      </p>
                      <Lines text={c.body} />
                    </CardBody>
                  </Card>
                </li>
              ))}
            </ul>
            {canManage && ticket.status !== "Closed" && <CommentForm ticket={ticket} />}
          </div>
        </Section>
      </div>
      {doing === "assign" && <AssignDialog ticket={ticket} onClose={close} />}
      {(doing === "resolve" || doing === "reopen") && (
        <StepDialog ticket={ticket} step={doing} onClose={close} />
      )}
      {doing === "close" && (
        <ActionDialog
          open
          onClose={close}
          title={`${msg("crm.closeTicket")}: ${ticket.number}`}
          description={msg("crm.closeBody")}
          submitLabel={msg("crm.closeTicket")}
          action={() => crmApi.closeTicket(ticket.id)}
          refresh={refresh}
        />
      )}
    </>
  );
}

const Lines = ({ text }: { text: string }) => (
  <span className="whitespace-pre-wrap break-words font-normal">{text}</span>
);

function CommentForm({ ticket }: { ticket: Ticket }) {
  const client = useQueryClient();
  const { setUnsaved } = useScreenTab();
  const { busy, problem, run } = useSubmit();
  const [body, setBody] = useState("");
  const [internal, setInternal] = useState(true);
  const send = async () => {
    await crmApi.comment(ticket.id, body.trim(), internal);
    setBody("");
    setUnsaved(false);
    await client.invalidateQueries({ queryKey: ["crm"] });
  };
  return (
    <form onSubmit={run(send)} className="space-y-3">
      {problem && <ProblemMessage problem={problem} />}
      <Field label={msg("crm.comment.new")} required>
        <Textarea rows={3} maxLength={2000} value={body} onChange={(e) => setBody(e.target.value)} />
      </Field>
      <div className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
        <Checkbox
          checked={internal}
          onCheckedChange={(on) => setInternal(on === true)}
          label={msg("crm.internalHint")}
        />
        <Button type="submit" loading={busy}>
          {msg("crm.comment.add")}
        </Button>
      </div>
    </form>
  );
}
