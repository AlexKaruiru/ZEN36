"use client";

import { useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { AmountInput, Field, Input, toast } from "@/components/ui";
import { useWorkspace } from "@/components/workspace/workspace";
import { contractsApi } from "@/lib/api/hr/contracts";
import type { Employee } from "@/lib/api/hr/payroll";
import { addDays, parseAmount, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { orNull } from "@/lib/text";
import { UsedBefore } from "./employee-dialog";
import { paths, refresh } from "./shared";

/** Somebody who left comes back: a new staff number, and the old record stays as it was. */
export function RehireDialog({ employee, onClose }: { employee: Employee; onClose: () => void }) {
  const { open } = useWorkspace();
  const [form, setForm] = useState({
    code: "",
    hireDate: today(),
    department: employee.department ?? "",
    jobTitle: employee.jobTitle ?? "",
    basic: employee.basicSalary.toString(),
  });
  const set = (patch: Partial<typeof form>) => setForm((f) => ({ ...f, ...patch }));
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("hr.rehire.title", { name: employee.name })}
      description={msg("hr.rehire.body")}
      submitLabel={msg("hr.rehire")}
      disabled={!form.code.trim() || !form.hireDate}
      action={() =>
        contractsApi.rehire(employee.code, {
          code: form.code.trim(),
          hireDate: form.hireDate,
          department: orNull(form.department),
          jobTitle: orNull(form.jobTitle),
          basicSalary: parseAmount(form.basic),
        })
      }
      refresh={refresh}
      onDone={(e) => {
        toast.success(msg("party.saved", { name: e.name }));
        open(`${paths.employees}/${encodeURIComponent(e.code)}`);
      }}
    >
      <div className="grid gap-4 sm:grid-cols-2">
        <Field label={msg("hr.rehire.code")} required>
          <Input
            value={form.code}
            maxLength={20}
            onChange={(e) => set({ code: e.target.value.toUpperCase() })}
          />
        </Field>
        <Field label={msg("hr.hired")} required>
          <Input
            type="date"
            min={employee.exitDate ? addDays(employee.exitDate, 1) : undefined}
            value={form.hireDate}
            onChange={(e) => set({ hireDate: e.target.value })}
          />
        </Field>
        <Field label={msg("hr.department")}>
          <UsedBefore
            field="department"
            value={form.department}
            onChange={(department) => set({ department })}
          />
        </Field>
        <Field label={msg("hr.jobTitle")}>
          <UsedBefore field="jobTitle" value={form.jobTitle} onChange={(jobTitle) => set({ jobTitle })} />
        </Field>
      </div>
      <Field label={msg("hr.basic")} required hint={msg("hr.basicHint")}>
        <AmountInput value={form.basic} onChange={(e) => set({ basic: e.target.value })} />
      </Field>
    </ActionDialog>
  );
}
