"use client";

import { useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { Alert, Field, toast } from "@/components/ui";
import { type PayItem, type PayItemKind, type PayrollTax, payrollApi } from "@/lib/api/hr/payroll";
import { msg } from "@/lib/i18n/msg";
import { PayAccountSelect, refresh } from "./shared";

const kenyan: [PayrollTax, PayItemKind][] = [
  ["IncomeTax", "Deduction"],
  ["Pension", "Deduction"],
  ["Pension", "EmployerCost"],
  ["Health", "Deduction"],
  ["HousingLevy", "Deduction"],
  ["HousingLevy", "EmployerCost"],
  ["TrainingLevy", "EmployerCost"],
];
/** The Kenyan statutory items this client does not have yet. */
export const missingKenyan = (items: Pick<PayItem, "tax" | "kind">[]) =>
  kenyan.filter(([tax, kind]) => !items.some((i) => i.tax === tax && i.kind === kind));

/** Code of an item that is not marked with its tax yet: the server would refuse. */
const usualCodes = ["PAYE", "NSSF", "NSSF-ER", "SHIF", "AHL", "AHL-ER", "NITA"];
const unmarked = (items: PayItem[]) => items.filter((i) => !i.tax && usualCodes.includes(i.code));

export function KenyanItemsDialog({ items, onClose }: { items: PayItem[]; onClose: () => void }) {
  const missing = missingKenyan(items);
  const taxes = [...new Set(missing.map(([tax]) => tax))];
  const older = unmarked(items);
  const owedOn = (tax: PayrollTax) => items.find((i) => i.tax === tax)?.liabilityAccountCode ?? "";
  const [expense, setExpense] = useState(
    () => items.find((i) => i.tax && i.expenseAccountCode)?.expenseAccountCode ?? "",
  );
  const [owed, setOwed] = useState<Record<PayrollTax, string>>(() => ({
    IncomeTax: owedOn("IncomeTax"),
    Pension: owedOn("Pension"),
    Health: owedOn("Health"),
    HousingLevy: owedOn("HousingLevy"),
    TrainingLevy: owedOn("TrainingLevy"),
  }));
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("pay.kenya")}
      description={msg("pay.kenyaBody")}
      submitLabel={msg("common.add")}
      disabled={older.length > 0 || !expense || taxes.some((t) => !owed[t])}
      action={() =>
        payrollApi.addKenyanItems({
          expenseAccountCode: expense,
          incomeTaxAccountCode: owed.IncomeTax,
          pensionAccountCode: owed.Pension,
          healthAccountCode: owed.Health,
          housingLevyAccountCode: owed.HousingLevy,
          trainingLevyAccountCode: owed.TrainingLevy,
        })
      }
      refresh={refresh}
      onDone={(added) => toast.success(msg("pay.kenyaDone", { names: added.map((i) => i.name).join(", ") }))}
    >
      {older.length > 0 && (
        <Alert tone="warning">
          {msg("pay.kenyaUnmarked", { names: older.map((i) => i.name).join(", ") })}
        </Alert>
      )}
      <Field label={msg("pay.kenyaExpense")} required>
        <PayAccountSelect type={["Expense"]} value={expense} onChange={setExpense} />
      </Field>
      {taxes.map((tax) => (
        <Field key={tax} label={msg("pay.kenyaOwed", { tax: msg(`pay.forTax.${tax}`) })} required>
          <PayAccountSelect
            type={["Liability"]}
            value={owed[tax]}
            onChange={(code) => setOwed((all) => ({ ...all, [tax]: code }))}
          />
        </Field>
      ))}
    </ActionDialog>
  );
}
