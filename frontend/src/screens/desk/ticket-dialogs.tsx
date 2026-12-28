"use client";

import { useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { PersonSelect } from "@/components/choice-select";
import { FilesInput } from "@/components/files-input";
import { Alert, Combobox, Field, Input, Select, Textarea, toast } from "@/components/ui";
import { deskApi, type Severity, type StaffTicket, type TicketMove } from "@/lib/api/desk/desk";
import { msg } from "@/lib/i18n/msg";
import { orNull } from "@/lib/text";
import { addFiles, isOpen, refresh, useChoices } from "./shared";

/** A new one, or changes what `ticket` says. */
export function TicketDialog({
  ticket,
  onClose,
  onSaved,
}: {
  ticket?: StaffTicket;
  onClose: () => void;
  onSaved?: (saved: StaffTicket) => void;
}) {
  const { data: choices } = useChoices();
  const [form, setForm] = useState({
    title: ticket?.title ?? "",
    description: ticket?.description ?? "",
    category: ticket?.categoryId ?? "",
    severity: ticket?.severity ?? ("Normal" as Severity),
    assignedTo: "",
  });
  const [files, setFiles] = useState<File[]>([]);
  const set = (patch: Partial<typeof form>) => setForm((f) => ({ ...f, ...patch }));
  const categories = choices?.categories ?? [];
  // One that is out of use stays on the tickets that have it.
  const offered =
    ticket && !categories.some((c) => c.id === ticket.categoryId)
      ? [...categories, { id: ticket.categoryId, name: ticket.category, escalateTo: ticket.escalateTo }]
      : categories;
  const behind = offered.find((c) => c.id === form.category)?.escalateTo;
  const level = choices?.severities.find((s) => s.severity === form.severity);
  const newTimes = ticket && ticket.severity !== form.severity;
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={ticket ? msg("party.edit", { name: ticket.number }) : msg("desk.new")}
      submitLabel={msg(ticket ? "desk.save" : "desk.create")}
      disabled={!form.category}
      action={async () => {
        const saved = await deskApi.save(ticket?.id, {
          title: form.title.trim(),
          description: orNull(form.description),
          categoryId: form.category,
          severity: form.severity,
          assignedTo: orNull(form.assignedTo),
        });
        await addFiles(saved.id, files);
        return saved;
      }}
      refresh={refresh}
      onDone={(saved) => {
        toast.success(msg("party.saved", { name: saved.number }));
        onSaved?.(saved);
      }}
    >
      {choices && offered.length === 0 && <Alert tone="warning">{msg("desk.noCategories")}</Alert>}
      <Field label={msg("desk.title")} required>
        <Input value={form.title} maxLength={200} onChange={(e) => set({ title: e.target.value })} />
      </Field>
      <Field label={msg("desk.description")}>
        <Textarea
          rows={4}
          maxLength={5000}
          value={form.description}
          onChange={(e) => set({ description: e.target.value })}
        />
      </Field>
      <Field label={msg("desk.category")} required hint={behind && msg("desk.behind", { name: behind })}>
        <Combobox
          options={offered.map((c) => ({ value: c.id, label: c.name }))}
          placeholder={msg(choices ? "desk.category.pick" : "common.loading")}
          value={form.category}
          onChange={(category) => set({ category })}
        />
      </Field>
      <Field
        label={msg("desk.severity")}
        required
        hint={
          level &&
          msg(newTimes ? "desk.severity.again" : "desk.severity.times", {
            meaning: level.meaning,
            answer: String(level.answerHours),
            resolve: String(level.resolveHours),
          })
        }
      >
        <Select value={form.severity} onChange={(e) => set({ severity: e.target.value as Severity })}>
          {(["Low", "Normal", "High", "Critical"] as const).map((s) => (
            <option key={s} value={s}>
              {msg(`desk.severity.${s}`)}
            </option>
          ))}
        </Select>
      </Field>
      {!ticket && (
        <>
          <Field label={msg("desk.assignedTo")} hint={msg("desk.assignLater")}>
            <PersonSelect
              people={choices?.people}
              value={form.assignedTo}
              onChange={(assignedTo) => set({ assignedTo })}
            />
          </Field>
          <div className="space-y-1.5">
            <p className="font-medium text-sm">{msg("desk.files")}</p>
            <FilesInput value={files} onChange={setFiles} />
            {choices && (
              <p className="text-muted text-xs">
                {msg("desk.files.hint", { size: String(choices.maxFileMegabytes) })}
              </p>
            )}
          </div>
        </>
      )}
    </ActionDialog>
  );
}

export function AssignDialog({ ticket, onClose }: { ticket: StaffTicket; onClose: () => void }) {
  const { data: choices } = useChoices();
  const [who, setWho] = useState("");
  const [note, setNote] = useState("");
  const label = msg(ticket.assignedTo ? "desk.passOn" : "desk.assign");
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={`${label}: ${ticket.number}`}
      submitLabel={label}
      disabled={!who.trim()}
      action={() => deskApi.assign(ticket.id, { assignedTo: who.trim(), note: orNull(note) })}
      refresh={refresh}
    >
      <Field label={msg("desk.assign.to")} required>
        <PersonSelect
          people={choices?.people.filter((p) => p.code !== ticket.assignedTo)}
          value={who}
          onChange={setWho}
        />
      </Field>
      <Field label={msg("desk.assign.note")}>
        <Textarea rows={2} maxLength={500} value={note} onChange={(e) => setNote(e.target.value)} />
      </Field>
    </ActionDialog>
  );
}

/** What a move does to this ticket: the backend asks for words when it solves it or opens it again. */
export function stepOf(ticket: Pick<StaffTicket, "status">, { kind }: TicketMove) {
  if (kind === "Closed") return "close";
  if (!isOpen(ticket)) return kind === "InProgress" || kind === "Reopened" ? "reopen" : "move";
  if (kind === "Solved" || kind === "Testing") return "resolve";
  return kind === "InProgress" && ticket.status === "Open" ? "start" : "move";
}

/** To another stage; which of `moves` is asked when there are several. */
export function MoveDialog({
  ticket,
  title,
  moves,
  onClose,
}: {
  ticket: StaffTicket;
  title: string;
  moves: TicketMove[];
  onClose: () => void;
}) {
  const [stageId, setStage] = useState(moves[0]?.stageId ?? "");
  const [text, setText] = useState("");
  const chosen = moves.find((m) => m.stageId === stageId);
  const step = chosen ? stepOf(ticket, chosen) : "move";
  const asks = step === "resolve" || step === "reopen";
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={`${title}: ${ticket.number}`}
      description={msg(`desk.${step}.body`)}
      submitLabel={title}
      action={() => deskApi.move(ticket.id, { stageId, text: orNull(text) })}
      refresh={refresh}
      onDone={(t) => toast.success(msg("desk.move.done", { number: t.number, stage: t.stage }))}
    >
      {moves.length > 1 && (
        <Field label={msg("desk.stage")} required>
          <Select value={stageId} onChange={(e) => setStage(e.target.value)}>
            {moves.map((m) => (
              <option key={m.stageId} value={m.stageId}>
                {m.name}
              </option>
            ))}
          </Select>
        </Field>
      )}
      <Field label={msg(asks ? `desk.${step}.text` : "desk.move.note")} required={asks}>
        <Textarea
          rows={3}
          maxLength={step === "resolve" ? 5000 : 500}
          value={text}
          onChange={(e) => setText(e.target.value)}
        />
      </Field>
    </ActionDialog>
  );
}
