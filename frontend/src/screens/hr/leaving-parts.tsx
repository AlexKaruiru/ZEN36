"use client";

import { useQuery } from "@tanstack/react-query";
import { useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { Badge, Checkbox, Field, Input, MonthInput, Select, Textarea, toast } from "@/components/ui";
import { useWorkspace } from "@/components/workspace/workspace";
import {
  type ClearanceCheck,
  type Leaving,
  type LeavingReason,
  type LeavingState,
  leavingApi,
} from "@/lib/api/hr/leaving";
import { today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { orNull } from "@/lib/text";
import { EmployeeSelect } from "./leave-parts";
import { paths, refresh } from "./shared";

const reasons: LeavingReason[] = ["Resigned", "ContractEnded", "Retired", "Redundant", "Dismissed", "Other"];

const tones = { Serving: "primary", Clearing: "warning", Cleared: "success", Withdrawn: "neutral" } as const;

export function LeavingBadge({ state }: { state: LeavingState }) {
  return <Badge tone={tones[state]}>{msg(`hr.leaving.state.${state}`)}</Badge>;
}

export const useLeavingSetup = () =>
  useQuery({ queryKey: ["hr", "leaving-setup"], queryFn: leavingApi.setup });

/** Enters a notice, or changes the last day and which pay waits. */
export function NoticeDialog({
  leaving,
  employeeCode = "",
  reason = "Resigned",
  lastDay = "",
  onClose,
}: {
  leaving?: Leaving;
  employeeCode?: string;
  /** To start with. */
  reason?: LeavingReason;
  lastDay?: string;
  onClose: () => void;
}) {
  const { open } = useWorkspace();
  const { data: setup } = useLeavingSetup();
  const [form, setForm] = useState({
    employee: leaving?.employeeCode ?? employeeCode,
    reason: leaving?.reason ?? reason,
    noticeOn: leaving?.noticeOn ?? ([lastDay || today(), today()].sort()[0] as string),
    lastDay: leaving?.lastDay ?? lastDay,
    note: leaving?.note ?? "",
  });
  const set = (patch: Partial<typeof form>) => setForm((f) => ({ ...f, ...patch }));
  // Until somebody chooses: what the settings say, from the month of the notice.
  const [holdTicked, setHolds] = useState<boolean | null>(leaving ? leaving.holdFrom !== null : null);
  const [holdMonth, setHoldMonth] = useState(leaving?.holdFrom ?? "");
  const holds = holdTicked ?? setup?.holdPay ?? false;
  const from = holdMonth || (form.noticeOn && `${form.noticeOn.slice(0, 7)}-01`);
  const same = { lastDay: form.lastDay, holdFrom: holds ? from : null, note: orNull(form.note) };
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg(leaving ? "hr.leaving.change" : "hr.leaving.enter")}
      description={!leaving && msg("hr.leaving.enterBody")}
      submitLabel={msg("common.save")}
      disabled={!form.employee || !form.lastDay || !setup}
      action={() =>
        leaving
          ? leavingApi.change(leaving.id, same)
          : leavingApi.enter({
              ...same,
              employeeCode: form.employee,
              reason: form.reason,
              noticeOn: form.noticeOn,
            })
      }
      refresh={refresh}
      onDone={(l) => {
        toast.success(msg("party.saved", { name: l.number }));
        if (!leaving) open(`${paths.leaving}/${l.id}`);
      }}
    >
      {!leaving && (
        <>
          <Field label={msg("hr.employee.one")} required>
            <EmployeeSelect value={form.employee} onChange={(employee) => set({ employee })} />
          </Field>
          <Field label={msg("hr.leaving.reason")} required>
            <Select value={form.reason} onChange={(e) => set({ reason: e.target.value as LeavingReason })}>
              {reasons.map((r) => (
                <option key={r} value={r}>
                  {msg(`hr.leaving.reason.${r}`)}
                </option>
              ))}
            </Select>
          </Field>
        </>
      )}
      <div className="grid gap-4 sm:grid-cols-2">
        {!leaving && (
          <Field label={msg("hr.leaving.noticeOn")} required>
            <Input type="date" value={form.noticeOn} onChange={(e) => set({ noticeOn: e.target.value })} />
          </Field>
        )}
        <Field label={msg("hr.lastDay")} required>
          <Input
            type="date"
            min={form.noticeOn}
            value={form.lastDay}
            onChange={(e) => set({ lastDay: e.target.value })}
          />
        </Field>
      </div>
      <Checkbox
        label={msg("hr.leaving.hold")}
        checked={holds}
        onCheckedChange={(on) => setHolds(on === true)}
      />
      {holds && (
        <Field label={msg("hr.leaving.holdFrom")} required hint={msg("hr.leaving.holdHint")}>
          <MonthInput value={from} onChange={setHoldMonth} />
        </Field>
      )}
      <Field label={msg("hr.leaving.note")}>
        <Textarea value={form.note} maxLength={500} onChange={(e) => set({ note: e.target.value })} />
      </Field>
    </ActionDialog>
  );
}

/** One thing to give back or settle: for everybody who leaves, or for one person. */
export function CheckDialog({
  check,
  title,
  save,
  onClose,
}: {
  check?: ClearanceCheck;
  title: string;
  save: (check: ClearanceCheck) => Promise<unknown>;
  onClose: () => void;
}) {
  const [area, setArea] = useState(check?.area ?? "");
  const [name, setName] = useState(check?.name ?? "");
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={title}
      submitLabel={msg("common.save")}
      action={() => save({ area: area.trim(), name: name.trim() })}
      refresh={refresh}
    >
      <Field label={msg("hr.clearance.name")} required hint={msg("hr.clearance.nameHint")}>
        <Input value={name} maxLength={150} onChange={(e) => setName(e.target.value)} />
      </Field>
      <Field label={msg("hr.clearance.area")} required hint={msg("hr.clearance.areaHint")}>
        <Input value={area} maxLength={50} onChange={(e) => setArea(e.target.value)} />
      </Field>
    </ActionDialog>
  );
}
