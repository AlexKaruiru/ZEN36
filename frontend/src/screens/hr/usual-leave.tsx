"use client";

import { useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { Checkbox, Input, toast } from "@/components/ui";
import { type LeaveType, leaveApi } from "@/lib/api/hr/leave";
import { msg } from "@/lib/i18n/msg";
import { refresh } from "./shared";

const kind = (code: string, days: string, isPaid = true, countsAllDays = false) => ({
  code,
  days,
  isPaid,
  countsAllDays,
});
/** Only a start: which ones a client has, and how many days, is theirs to say. */
const usual = [
  kind("ANNUAL", "21"),
  kind("SICK", "14"),
  kind("MATERNITY", "90", true, true),
  kind("PATERNITY", "14", true, true),
  kind("BEREAVEMENT", "5"),
  kind("UNPAID", "", false),
];
const nameOf = (code: string) => msg(`hr.leave.usual.${code}` as "hr.leave.usual");

/** The usual kinds this client does not have yet. */
export const missingKinds = (types: Pick<LeaveType, "code" | "name">[]) =>
  usual.filter(
    (u) => !types.some((t) => t.code === u.code || t.name.toLowerCase() === nameOf(u.code).toLowerCase()),
  );

export function UsualLeaveDialog({ types, onClose }: { types: LeaveType[]; onClose: () => void }) {
  const [rows, setRows] = useState(() => missingKinds(types).map((u) => ({ ...u, on: false })));
  const set = (code: string, patch: { on?: boolean; days?: string }) =>
    setRows((all) => all.map((r) => (r.code === code ? { ...r, ...patch } : r)));
  // Those that went through before one was refused are not sent again.
  const [made] = useState(() => new Set<string>());
  const add = async () => {
    for (const r of rows) {
      if (!r.on || made.has(r.code)) continue;
      await leaveApi.createType({
        code: r.code,
        name: nameOf(r.code),
        daysPerYear: r.days === "" ? null : Number(r.days),
        isPaid: r.isPaid,
        countsAllDays: r.countsAllDays,
        carryOverDays: 0,
      });
      made.add(r.code);
    }
  };
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("hr.leave.usual")}
      description={msg("hr.leave.usualBody")}
      submitLabel={msg("common.add")}
      disabled={!rows.some((r) => r.on)}
      action={add}
      refresh={refresh}
      onDone={() => toast.success(msg("hr.leave.usualDone"))}
    >
      <ul className="space-y-3">
        {rows.map((r) => (
          <li key={r.code} className="flex items-center justify-between gap-4">
            <Checkbox
              label={nameOf(r.code)}
              checked={r.on}
              onCheckedChange={(on) => set(r.code, { on: on === true })}
            />
            <span className="w-28 shrink-0">
              <Input
                type="number"
                min={0.25}
                max={366}
                step={0.25}
                aria-label={msg("hr.leave.usualDays", { name: nameOf(r.code) })}
                placeholder={msg("hr.leave.noLimit")}
                disabled={!r.on}
                value={r.days}
                onChange={(e) => set(r.code, { days: e.target.value })}
              />
            </span>
          </li>
        ))}
      </ul>
    </ActionDialog>
  );
}
