"use client";

import { useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { AddLine, RemoveLine } from "@/components/line-buttons";
import { Alert, AmountInput, Combobox, Field, toast } from "@/components/ui";
import { type Employee, type PayItem, payrollApi } from "@/lib/api/hr/payroll";
import { parseAmount } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { howText, refresh } from "./shared";

interface Line {
  key: number;
  code: string;
  amount: string;
}

/** The employee's own pay items: an allowance, a loan. Those for everyone are not chosen here. */
export function EmployeeItemsDialog({
  employee,
  items,
  onClose,
}: {
  employee: Employee;
  items: PayItem[];
  onClose: () => void;
}) {
  const choices = items.filter((i) => i.isActive && !i.appliesToAll);
  const find = (code: string) => choices.find((i) => i.code === code);
  const [lines, setLines] = useState<Line[]>(() =>
    employee.payItems
      .filter((p) => find(p.payItemCode))
      .map((p, key) => ({ key, code: p.payItemCode, amount: p.amount?.toString() ?? "" })),
  );
  // Switched off since: the backend takes them no more.
  const dropped = employee.payItems.filter((p) => !find(p.payItemCode)).map((p) => p.payItemCode);
  const change = (key: number, patch: Partial<Line>) =>
    setLines((all) => all.map((l) => (l.key === key ? { ...l, ...patch } : l)));
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("hr.items.of", { name: employee.name })}
      description={msg("hr.nextRun")}
      submitLabel={msg("hr.items.save")}
      disabled={lines.some((l) => !l.code)}
      action={() =>
        payrollApi.setEmployeeItems(
          employee.code,
          lines.map((l) => ({
            payItemCode: l.code,
            amount: find(l.code)?.method === "Fixed" ? parseAmount(l.amount) : null,
          })),
        )
      }
      refresh={refresh}
      onDone={(saved) => toast.success(msg("party.saved", { name: saved.name }))}
    >
      {dropped.length > 0 && (
        <Alert tone="warning">{msg("hr.items.dropped", { items: dropped.join(", ") })}</Alert>
      )}
      {lines.map((line, i) => {
        const item = find(line.code);
        return (
          <div key={line.key} className="flex items-end gap-2">
            <Field label={msg("pay.item")} required hideLabel={i > 0} className="flex-1">
              <Combobox
                options={choices
                  .filter((c) => c.code === line.code || !lines.some((l) => l.code === c.code))
                  .map((c) => ({ value: c.code, label: c.name, hint: msg(`pay.kind.${c.kind}`) }))}
                placeholder={msg("pay.pickItem")}
                value={line.code}
                onChange={(code) => change(line.key, { code })}
              />
            </Field>
            {item && item.method !== "Fixed" ? (
              <p className="w-36 pb-2 text-muted text-sm">{howText(item)}</p>
            ) : (
              <Field label={msg("doc.amount")} required hideLabel={i > 0} className="w-36">
                <AmountInput
                  value={line.amount}
                  onChange={(e) => change(line.key, { amount: e.target.value })}
                />
              </Field>
            )}
            <RemoveLine
              line={i + 1}
              disabled={false}
              onClick={() => setLines((all) => all.filter((l) => l.key !== line.key))}
            />
          </div>
        );
      })}
      {lines.length === 0 && <p className="text-muted text-sm">{msg("hr.items.none")}</p>}
      <AddLine
        onClick={() =>
          setLines((all) => [
            ...all,
            { key: Math.max(-1, ...all.map((l) => l.key)) + 1, code: "", amount: "" },
          ])
        }
      />
    </ActionDialog>
  );
}
