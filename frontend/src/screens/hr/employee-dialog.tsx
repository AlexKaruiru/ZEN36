"use client";

import { useId, useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { AmountInput, Field, Input, toast } from "@/components/ui";
import { type Employee, payrollApi } from "@/lib/api/hr/payroll";
import { parseAmount, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { refresh, useEmployees } from "./shared";

/** Free text, with what other employees have to choose from: the same department is then written the same way. */
export function UsedBefore({
  field,
  value,
  onChange,
}: {
  field: "department" | "jobTitle";
  value: string;
  onChange: (value: string) => void;
}) {
  const id = useId();
  const { data = [] } = useEmployees();
  const used = [...new Set(data.map((e) => e[field]).filter((v) => v !== null))].sort();
  return (
    <>
      <Input
        list={id}
        value={value}
        maxLength={100}
        autoComplete="off"
        onChange={(e) => onChange(e.target.value)}
      />
      <datalist id={id}>
        {used.map((v) => (
          <option key={v} value={v} />
        ))}
      </datalist>
    </>
  );
}

/** Leave `employee` out to add a new one. */
export function EmployeeDialog({
  employee,
  onClose,
  onSaved,
}: {
  employee?: Employee;
  onClose: () => void;
  onSaved?: (saved: Employee) => void;
}) {
  const [form, setForm] = useState({
    code: "",
    name: employee?.name ?? "",
    department: employee?.department ?? "",
    jobTitle: employee?.jobTitle ?? "",
    hireDate: employee?.hireDate ?? today(),
    exitDate: employee?.exitDate ?? "",
    basic: employee?.basicSalary.toString() ?? "",
  });
  const set = (patch: Partial<typeof form>) => setForm((f) => ({ ...f, ...patch }));
  const save = () => {
    const details = {
      name: form.name.trim(),
      department: form.department.trim() || null,
      jobTitle: form.jobTitle.trim() || null,
      hireDate: form.hireDate,
      exitDate: form.exitDate || null,
      basicSalary: parseAmount(form.basic),
    };
    return employee
      ? payrollApi.updateEmployee(employee.code, details)
      : payrollApi.createEmployee({ ...details, code: form.code.trim() });
  };
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={employee ? msg("party.edit", { name: employee.name }) : msg("hr.employee.new")}
      description={employee && msg("hr.nextRun")}
      submitLabel={msg("hr.employee.save")}
      action={save}
      refresh={refresh}
      onDone={(saved) => {
        toast.success(msg("party.saved", { name: saved.name }));
        onSaved?.(saved);
      }}
    >
      <Field label={msg("ledger.col.name")} required>
        <Input value={form.name} maxLength={200} onChange={(e) => set({ name: e.target.value })} />
      </Field>
      {!employee && (
        <Field label={msg("hr.staffNo")} required hint={msg("item.codeHint")}>
          <Input
            value={form.code}
            maxLength={20}
            onChange={(e) => set({ code: e.target.value.toUpperCase() })}
          />
        </Field>
      )}
      <div className="grid gap-4 sm:grid-cols-2">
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
        <Field label={msg("hr.hired")} required>
          <Input type="date" value={form.hireDate} onChange={(e) => set({ hireDate: e.target.value })} />
        </Field>
        <Field
          label={msg("hr.lastDay")}
          hint={msg(employee?.hasGivenNotice ? "hr.lastDayNotice" : "hr.lastDayHint")}
        >
          <Input
            type="date"
            min={form.hireDate}
            disabled={employee?.hasGivenNotice}
            value={form.exitDate}
            onChange={(e) => set({ exitDate: e.target.value })}
          />
        </Field>
      </div>
      <Field label={msg("hr.basic")} required hint={msg("hr.basicHint")}>
        <AmountInput value={form.basic} onChange={(e) => set({ basic: e.target.value })} />
      </Field>
    </ActionDialog>
  );
}
