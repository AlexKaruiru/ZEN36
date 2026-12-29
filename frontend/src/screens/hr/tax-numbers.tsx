"use client";

import { useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { Field, Input, toast } from "@/components/ui";
import { type Employee, payrollApi, type TaxNumbers } from "@/lib/api/hr/payroll";
import { msg } from "@/lib/i18n/msg";
import { refresh } from "./shared";

export const taxNumberFields = ["kraPin", "idNumber", "nssfNumber", "shaNumber"] as const;

/** What the monthly returns need to know about an employee. */
export function TaxNumbersDialog({ employee, onClose }: { employee: Employee; onClose: () => void }) {
  const [form, setForm] = useState<TaxNumbers>(employee.taxNumbers);
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("hr.taxNumbers.of", { name: employee.name })}
      description={msg("hr.taxNumbers.body")}
      submitLabel={msg("common.save")}
      action={() => payrollApi.setTaxNumbers(employee.code, form)}
      refresh={refresh}
      onDone={(saved) => toast.success(msg("party.saved", { name: saved.name }))}
    >
      {taxNumberFields.map((key) => (
        <Field key={key} label={msg(`hr.${key}`)} hint={key === "kraPin" && msg("hr.kraPinHint")}>
          <Input
            value={form[key] ?? ""}
            maxLength={key === "kraPin" ? 11 : 20}
            onChange={(e) => setForm((f) => ({ ...f, [key]: e.target.value.toUpperCase().trim() || null }))}
          />
        </Field>
      ))}
    </ActionDialog>
  );
}
