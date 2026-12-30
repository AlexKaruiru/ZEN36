"use client";

import { useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { AmountInput, Badge, Checkbox, Field, Input, Select, Textarea, toast } from "@/components/ui";
import { useWorkspace } from "@/components/workspace/workspace";
import {
  type Suspension,
  type SuspensionOutcome,
  type SuspensionState,
  suspensionsApi,
} from "@/lib/api/hr/contracts";
import { parseAmount, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { orNull } from "@/lib/text";
import { EmployeeSelect } from "./leave-parts";
import { paths, refresh } from "./shared";

const tones = { Coming: "primary", Running: "warning", Ended: "neutral", Cancelled: "neutral" } as const;
const outcomes: SuspensionOutcome[] = ["Cleared", "Warned", "Dismissed", "Other"];

export function SuspensionBadge({ state }: { state: SuspensionState }) {
  return <Badge tone={tones[state]}>{msg(`hr.suspension.state.${state}`)}</Badge>;
}

/** Suspends somebody, or changes a suspension that is not over. */
export function SuspensionDialog({ suspension, onClose }: { suspension?: Suspension; onClose: () => void }) {
  const { open } = useWorkspace();
  const [form, setForm] = useState({
    employee: suspension?.employeeCode ?? "",
    from: suspension?.fromDate ?? today(),
    until: suspension?.expectedUntil ?? "",
    pay: String(suspension?.payPercent ?? 100),
    close: suspension?.closeSignIn ?? false,
    reason: suspension?.reason ?? "",
  });
  const set = (patch: Partial<typeof form>) => setForm((f) => ({ ...f, ...patch }));
  const payFixed = suspension?.months.some((m) => m.counted) ?? false;
  const terms = {
    expectedUntil: orNull(form.until),
    payPercent: parseAmount(form.pay),
    closeSignIn: form.close,
    reason: form.reason.trim(),
  };
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={suspension ? msg("party.edit", { name: suspension.number }) : msg("hr.suspension.new")}
      description={!suspension && msg("hr.suspension.newBody")}
      submitLabel={msg(suspension ? "common.save" : "hr.suspension.do")}
      disabled={!form.employee || !form.from || !form.reason.trim()}
      action={() =>
        suspension
          ? suspensionsApi.change(suspension.id, terms)
          : suspensionsApi.suspend({ ...terms, employeeCode: form.employee, fromDate: form.from })
      }
      refresh={refresh}
      onDone={(s) => {
        toast.success(msg("party.saved", { name: s.number }));
        if (!suspension) open(`${paths.suspensions}/${s.id}`);
      }}
    >
      {!suspension && (
        <Field label={msg("hr.employee.one")} required>
          <EmployeeSelect value={form.employee} onChange={(employee) => set({ employee })} />
        </Field>
      )}
      <div className="grid gap-4 sm:grid-cols-2">
        {!suspension && (
          <Field label={msg("hr.suspension.from")} required>
            <Input type="date" value={form.from} onChange={(e) => set({ from: e.target.value })} />
          </Field>
        )}
        <Field label={msg("hr.suspension.until")} hint={msg("hr.suspension.untilHint")}>
          <Input
            type="date"
            min={form.from}
            value={form.until}
            onChange={(e) => set({ until: e.target.value })}
          />
        </Field>
      </div>
      <Field
        label={msg("hr.suspension.pay")}
        required
        hint={msg(payFixed ? "hr.suspension.payFixed" : "hr.suspension.payHint")}
      >
        <AmountInput value={form.pay} disabled={payFixed} onChange={(e) => set({ pay: e.target.value })} />
      </Field>
      <Checkbox
        label={msg("hr.suspension.close")}
        checked={form.close}
        onCheckedChange={(on) => set({ close: on === true })}
      />
      <Field label={msg("hr.leave.reason")} required>
        <Textarea value={form.reason} maxLength={500} onChange={(e) => set({ reason: e.target.value })} />
      </Field>
    </ActionDialog>
  );
}

export function EndSuspensionDialog({
  suspension,
  onClose,
}: {
  suspension: Suspension;
  onClose: () => void;
}) {
  const [on, setOn] = useState([suspension.fromDate, today()].sort()[1] ?? "");
  const [outcome, setOutcome] = useState<SuspensionOutcome>("Cleared");
  const [note, setNote] = useState("");
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("hr.suspension.endTitle", { name: suspension.employeeName })}
      description={msg("hr.suspension.endBody")}
      submitLabel={msg("hr.suspension.end")}
      disabled={!on}
      action={() => suspensionsApi.end(suspension.id, { endedOn: on, outcome, note: orNull(note) })}
      refresh={refresh}
      onDone={(s) => toast.success(msg("party.saved", { name: s.number }))}
    >
      <div className="grid gap-4 sm:grid-cols-2">
        <Field label={msg("hr.suspension.lastDay")} required>
          <Input type="date" min={suspension.fromDate} value={on} onChange={(e) => setOn(e.target.value)} />
        </Field>
        <Field label={msg("hr.suspension.outcome")} required>
          <Select value={outcome} onChange={(e) => setOutcome(e.target.value as SuspensionOutcome)}>
            {outcomes.map((o) => (
              <option key={o} value={o}>
                {msg(`hr.suspension.outcome.${o}`)}
              </option>
            ))}
          </Select>
        </Field>
      </div>
      <Field label={msg("hr.leaving.note")}>
        <Textarea value={note} maxLength={500} onChange={(e) => setNote(e.target.value)} />
      </Field>
    </ActionDialog>
  );
}
