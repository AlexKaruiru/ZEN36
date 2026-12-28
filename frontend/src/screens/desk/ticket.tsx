"use client";

import { useQuery, useQueryClient } from "@tanstack/react-query";
import { useEffect, useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { FileActions } from "@/components/documents/stored-file";
import { FilesInput } from "@/components/files-input";
import { ProblemMessage } from "@/components/problem-message";
import { QueryState } from "@/components/query-state";
import {
  Button,
  Card,
  CardBody,
  Facts,
  Field,
  PageHeader,
  Section,
  Tabs,
  Textarea,
  toast,
} from "@/components/ui";
import { useSubmit } from "@/components/use-submit";
import { useScreenTab, useWorkspace } from "@/components/workspace/workspace";
import {
  deskApi,
  type Severity,
  type StaffTicket,
  type StageKind,
  type TicketEvent,
  type TicketFile,
  type TicketMove,
} from "@/lib/api/desk/desk";
import { formatDateTime, formatSize } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { same } from "@/lib/text";
import { addFiles, refresh, SeverityBadge, TicketState, ticketsPath } from "./shared";
import { AssignDialog, MoveDialog, stepOf, TicketDialog } from "./ticket-dialogs";

export default function StaffTicketScreen() {
  const id = useScreenTab().params.id ?? "";
  const ticket = useQuery({ queryKey: ["desk", "ticket", id], queryFn: () => deskApi.ticket(id) });
  return <QueryState query={ticket}>{(t) => <TicketPage ticket={t} />}</QueryState>;
}

type Moving = { title: string; moves: TicketMove[] };

function TicketPage({ ticket }: { ticket: StaffTicket }) {
  const { setTitle } = useScreenTab();
  const { open } = useWorkspace();
  useEffect(() => setTitle(ticket.number), [setTitle, ticket.number]);
  const [doing, setDoing] = useState<"edit" | "assign" | "delete" | Moving | null>(null);
  const stop = () => setDoing(null);
  const { can, moves } = ticket;
  // The usual next steps have their own button; a ticket is sent to test, or to a client's own stage, with "Change stage".
  const first = (step: ReturnType<typeof stepOf>, ...kinds: StageKind[]) =>
    kinds.flatMap((k) => moves.filter((m) => m.kind === k && stepOf(ticket, m) === step))[0];
  const usual = [
    { step: "reopen" as const, move: first("reopen", "Reopened", "InProgress") },
    { step: "resolve" as const, move: first("resolve", "Solved") },
    { step: "start" as const, move: first("start", "InProgress") },
    { step: "close" as const, move: first("close", "Closed") },
  ].flatMap(({ step, move }) => (move ? [{ title: msg(`desk.${step}`), moves: [move] }] : []));
  return (
    <>
      <PageHeader
        title={
          <span className="flex flex-wrap items-center gap-3">
            {ticket.title}
            <TicketState {...ticket} />
          </span>
        }
        description={ticket.number}
        actions={
          <>
            {can.delete && (
              <Button variant="ghost" onClick={() => setDoing("delete")}>
                {msg("desk.delete")}
              </Button>
            )}
            {can.edit && (
              <Button variant="secondary" onClick={() => setDoing("edit")}>
                {msg("common.edit")}
              </Button>
            )}
            {can.assign && (
              <Button variant="secondary" onClick={() => setDoing("assign")}>
                {msg(ticket.assignedTo ? "desk.passOn" : "desk.assign")}
              </Button>
            )}
            {moves.length > usual.length && (
              <Button variant="secondary" onClick={() => setDoing({ title: msg("desk.changeStage"), moves })}>
                {msg("desk.changeStage")}
              </Button>
            )}
            {usual.map((step, i) => (
              <Button
                key={step.title}
                variant={i === usual.length - 1 ? "primary" : "secondary"}
                onClick={() => setDoing(step)}
              >
                {step.title}
              </Button>
            ))}
          </>
        }
      />
      <div className="space-y-6">
        <Card>
          <CardBody>
            <Facts
              items={[
                { label: msg("desk.assignedTo"), value: ticket.assignedTo ?? msg("desk.nobody") },
                { label: msg("desk.severity"), value: <SeverityBadge severity={ticket.severity} /> },
                { label: msg("desk.category"), value: ticket.category },
                { label: msg("desk.escalateTo"), value: ticket.escalateTo },
                { label: msg("desk.madeBy"), value: ticket.createdBy },
                { label: msg("desk.madeAt"), value: formatDateTime(ticket.openedAt) },
                ticket.answeredAt
                  ? { label: msg("desk.answered"), value: formatDateTime(ticket.answeredAt) }
                  : { label: msg("desk.answerBy"), value: formatDateTime(ticket.answerBy) },
                { label: msg("desk.dueAt"), value: formatDateTime(ticket.dueAt) },
                {
                  label: msg("desk.solvedAt"),
                  value: ticket.resolvedAt && formatDateTime(ticket.resolvedAt),
                },
                { label: msg("desk.solvedBy"), value: ticket.resolvedBy },
                {
                  label: msg("desk.description"),
                  value: ticket.description && <Lines text={ticket.description} />,
                  wide: true,
                },
                {
                  label: msg("desk.resolution"),
                  value: ticket.resolution && <Lines text={ticket.resolution} />,
                  wide: true,
                },
              ]}
            />
          </CardBody>
        </Card>
        <TicketFiles ticket={ticket} />
        <Tabs
          tabs={[
            {
              id: "comments",
              label: `${msg("desk.comments")} (${ticket.comments.length})`,
              content: <Comments ticket={ticket} />,
            },
            { id: "activity", label: msg("desk.activity"), content: <Activity events={ticket.events} /> },
          ]}
        />
      </div>
      {doing === "edit" && <TicketDialog ticket={ticket} onClose={stop} />}
      {doing === "assign" && <AssignDialog ticket={ticket} onClose={stop} />}
      {typeof doing === "object" && doing && <MoveDialog ticket={ticket} {...doing} onClose={stop} />}
      {doing === "delete" && (
        <ActionDialog
          open
          onClose={stop}
          title={`${msg("desk.delete")}: ${ticket.number}`}
          description={msg("desk.delete.body")}
          submitLabel={msg("desk.delete")}
          danger
          action={() => deskApi.remove(ticket.id)}
          refresh={[["desk", "tickets"]]}
          onDone={() => {
            toast.success(msg("desk.delete.done", { number: ticket.number }));
            open(ticketsPath);
          }}
        />
      )}
    </>
  );
}

const Lines = ({ text }: { text: string }) => (
  <span className="whitespace-pre-wrap break-words font-normal">{text}</span>
);

function TicketFiles({ ticket }: { ticket: StaffTicket }) {
  const [adding, setAdding] = useState(false);
  const own = ticket.files.filter((f) => !f.commentId);
  return (
    <Section
      title={msg("desk.files")}
      actions={
        ticket.status !== "Closed" && (
          <Button variant="secondary" size="sm" onClick={() => setAdding(true)}>
            {msg("desk.files.add")}
          </Button>
        )
      }
    >
      {own.length > 0 ? (
        <Card>
          <CardBody>
            <FileList ticket={ticket} files={own} />
          </CardBody>
        </Card>
      ) : (
        <p className="text-muted">{msg("desk.files.empty")}</p>
      )}
      {adding && <AddFilesDialog ticket={ticket} onClose={() => setAdding(false)} />}
    </Section>
  );
}

function AddFilesDialog({ ticket, onClose }: { ticket: StaffTicket; onClose: () => void }) {
  const [files, setFiles] = useState<File[]>([]);
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={`${msg("desk.files.add")}: ${ticket.number}`}
      submitLabel={msg("desk.files.add")}
      disabled={files.length === 0}
      action={() => addFiles(ticket.id, files)}
      refresh={refresh}
    >
      <FilesInput value={files} onChange={setFiles} />
    </ActionDialog>
  );
}

function FileList({ ticket, files }: { ticket: StaffTicket; files: TicketFile[] }) {
  const [removing, setRemoving] = useState<TicketFile | null>(null);
  return (
    <>
      <ul className="space-y-1">
        {files.map((f) => (
          <li key={f.id} className="flex flex-wrap items-center gap-x-3 gap-y-1 text-sm">
            <span className="min-w-0 break-words font-medium">{f.fileName}</span>
            <span className="text-muted">
              {formatSize(f.sizeBytes)}, {f.addedBy}
            </span>
            <span className="ml-auto flex flex-wrap">
              <FileActions
                name={f.fileName}
                fileKey={[f.id]}
                load={() => deskApi.file(ticket.id, f.id)}
                download={() => deskApi.downloadFile(ticket.id, f)}
              />
              {f.canRemove && (
                <Button
                  variant="ghost"
                  size="sm"
                  aria-label={msg("desk.file.removeOne", { name: f.fileName })}
                  onClick={() => setRemoving(f)}
                >
                  {msg("desk.file.remove")}
                </Button>
              )}
            </span>
          </li>
        ))}
      </ul>
      {removing && (
        <ActionDialog
          open
          onClose={() => setRemoving(null)}
          title={msg("desk.file.removeOne", { name: removing.fileName })}
          description={msg("desk.file.removeBody")}
          submitLabel={msg("desk.file.remove")}
          danger
          action={() => deskApi.removeFile(ticket.id, removing.id)}
          refresh={refresh}
        />
      )}
    </>
  );
}

function Comments({ ticket }: { ticket: StaffTicket }) {
  return (
    <div className="space-y-3">
      {ticket.comments.length === 0 && <p className="text-muted">{msg("desk.comments.empty")}</p>}
      <ul className="space-y-3">
        {ticket.comments.map((c) => {
          const files = ticket.files.filter((f) => f.commentId === c.id);
          return (
            <li key={c.id}>
              <Card>
                <CardBody>
                  <p className="mb-1 flex flex-wrap items-center gap-2 text-muted text-sm">
                    <span className="font-medium text-ink">{c.writtenBy}</span>
                    {formatDateTime(c.writtenAt)}
                  </p>
                  <Lines text={c.body} />
                  {files.length > 0 && (
                    <div className="mt-3 border-line border-t pt-2">
                      <FileList ticket={ticket} files={files} />
                    </div>
                  )}
                </CardBody>
              </Card>
            </li>
          );
        })}
      </ul>
      {ticket.status !== "Closed" && <CommentForm ticket={ticket} />}
    </div>
  );
}

function CommentForm({ ticket }: { ticket: StaffTicket }) {
  const client = useQueryClient();
  const { setUnsaved } = useScreenTab();
  const { busy, problem, run } = useSubmit();
  const [body, setBody] = useState("");
  const [files, setFiles] = useState<File[]>([]);
  const send = async () => {
    const { id } = await deskApi.comment(ticket.id, body.trim());
    await addFiles(ticket.id, files, id);
    setBody("");
    setFiles([]);
    setUnsaved(false);
    await client.invalidateQueries({ queryKey: ["desk"] });
  };
  return (
    <form onSubmit={run(send)} className="space-y-3">
      {problem && <ProblemMessage problem={problem} />}
      <Field label={msg("desk.comment.new")} required>
        <Textarea rows={3} maxLength={5000} value={body} onChange={(e) => setBody(e.target.value)} />
      </Field>
      <div className="flex flex-wrap items-end justify-between gap-3">
        <FilesInput value={files} onChange={setFiles} />
        <Button type="submit" loading={busy}>
          {msg("desk.comment.add")}
        </Button>
      </div>
    </form>
  );
}

/** What happened, in words; the note stands below it. */
export function eventText({ kind, by, from, to }: TicketEvent): string {
  const who = { by, from: from ?? "", to: to ?? "" };
  if (kind === "Created" && to) return msg("desk.event.CreatedFor", who);
  if (kind === "Assigned" && same(to, by)) return msg("desk.event.Taken", who);
  if (kind === "Assigned" && from) return msg("desk.event.Reassigned", who);
  if (kind === "Edited" && from && to) {
    return msg("desk.event.EditedSeverity", {
      by,
      from: msg(`desk.severity.${from as Severity}`),
      to: msg(`desk.severity.${to as Severity}`),
    });
  }
  if (kind === "Closed" && by.startsWith("system:")) return msg("desk.event.ClosedItself");
  const text = msg(`desk.event.${kind}`, who);
  // These name the stage it came to, as the client calls it.
  const staged = kind === "Started" || kind === "Resolved" || kind === "Reopened" || kind === "Closed";
  return staged && to ? `${text} (${to})` : text;
}

const Activity = ({ events }: { events: TicketEvent[] }) => (
  <ol aria-label={msg("desk.activity")} className="space-y-4 border-line border-l-2 pl-4 text-sm">
    {events.toReversed().map((e) => (
      <li key={e.id}>
        <p className="font-medium">{eventText(e)}</p>
        {e.note && <p className="whitespace-pre-wrap break-words">{e.note}</p>}
        <p className="text-muted text-xs">{formatDateTime(e.at)}</p>
      </li>
    ))}
  </ol>
);
