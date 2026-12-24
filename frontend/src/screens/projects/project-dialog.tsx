"use client";

import { useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { ChoiceSelect, PersonSelect } from "@/components/choice-select";
import { AmountInput, Field, Input, Select, toast } from "@/components/ui";
import { useWorkspace } from "@/components/workspace/workspace";
import { type BillingMethod, type Project, projectsApi } from "@/lib/api/projects/projects";
import { parseAmount, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { billingText, refresh, useChoices } from "./shared";

const methods: BillingMethod[] = ["TimeAndMaterials", "FixedPrice", "NonBillable"];

/** Leave `project` out to add a new one. */
export function ProjectDialog({
  project,
  onClose,
  onSaved,
}: {
  project?: Project;
  onClose: () => void;
  onSaved?: (saved: Project) => void;
}) {
  const { userName } = useWorkspace();
  const { data: choices } = useChoices();
  const [form, setForm] = useState({
    code: "",
    name: project?.name ?? "",
    manager: project?.manager ?? userName,
    billing: project?.billing ?? ("TimeAndMaterials" as BillingMethod),
    customer: project?.customerCode ?? "",
    contractValue: project?.contractValue ? project.contractValue.toString() : "",
    account: project?.incomeAccountCode ?? "",
    taxCode: project?.taxCode ?? "",
    branch: project?.branch ?? "",
    startDate: project?.startDate ?? today(),
    endDate: project?.endDate ?? "",
  });
  const set = (patch: Partial<typeof form>) => setForm((f) => ({ ...f, ...patch }));
  const billed = form.billing !== "NonBillable";
  const fixed = form.billing === "FixedPrice";
  const invoiced = (project?.billed ?? 0) > 0; // then how it is billed, and to whom, stays
  const save = () => {
    const details = {
      name: form.name.trim(),
      manager: form.manager.trim(),
      billing: form.billing,
      startDate: form.startDate,
      endDate: form.endDate || null,
      customerCode: billed ? form.customer : null,
      contractValue: fixed ? parseAmount(form.contractValue) : 0,
      incomeAccountCode: billed ? form.account : null,
      taxCode: (billed && form.taxCode) || null,
      branch: form.branch || null,
    };
    return project
      ? projectsApi.update(project.code, details)
      : projectsApi.create({ ...details, code: form.code.trim() });
  };
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={project ? msg("party.edit", { name: project.name }) : msg("prj.project.new")}
      submitLabel={msg("prj.project.save")}
      disabled={!form.manager || (billed && !(form.customer && form.account))}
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
      {!project && (
        <Field label={msg("ledger.col.code")} required hint={msg("item.codeHint")}>
          <Input
            value={form.code}
            maxLength={20}
            onChange={(e) => set({ code: e.target.value.toUpperCase() })}
          />
        </Field>
      )}
      <Field label={msg("prj.manager")} required hint={msg("prj.managerHint")}>
        <PersonSelect
          people={choices?.people}
          value={form.manager}
          onChange={(manager) => set({ manager })}
        />
      </Field>
      <div className="grid gap-4 sm:grid-cols-2">
        <Field label={msg("prj.starts")} required>
          <Input type="date" value={form.startDate} onChange={(e) => set({ startDate: e.target.value })} />
        </Field>
        <Field label={msg("prj.ends")}>
          <Input
            type="date"
            min={form.startDate}
            value={form.endDate}
            onChange={(e) => set({ endDate: e.target.value })}
          />
        </Field>
      </div>
      <Field
        label={msg("prj.billedBy")}
        required
        hint={msg(invoiced ? "prj.billingFixed" : `prj.billingHint.${form.billing}`)}
      >
        <Select
          value={form.billing}
          disabled={invoiced}
          onChange={(e) => set({ billing: e.target.value as BillingMethod })}
        >
          {methods.map((m) => (
            <option key={m} value={m}>
              {billingText(m)}
            </option>
          ))}
        </Select>
      </Field>
      {fixed && (
        <Field label={msg("prj.contractValue")} required hint={msg("prj.beforeTax")}>
          <AmountInput value={form.contractValue} onChange={(e) => set({ contractValue: e.target.value })} />
        </Field>
      )}
      {billed && (
        <>
          <Field label={msg("prj.customer")} required>
            <ChoiceSelect
              options={choices?.customers}
              placeholder={msg("ar.pickParty")}
              disabled={invoiced}
              value={form.customer}
              onChange={(customer) => set({ customer })}
            />
          </Field>
          <Field label={msg("prj.incomeAccount")} required>
            <ChoiceSelect
              codeFirst
              options={choices?.incomeAccounts}
              placeholder={msg("ledger.journal.pickAccount")}
              value={form.account}
              onChange={(account) => set({ account })}
            />
          </Field>
          <Field label={msg("doc.taxCode")}>
            <Select value={form.taxCode} onChange={(e) => set({ taxCode: e.target.value })}>
              <option value="">{msg("doc.noTax")}</option>
              {choices?.taxCodes.map((t) => (
                <option key={t.code} value={t.code}>
                  {t.code} {t.name}
                </option>
              ))}
            </Select>
          </Field>
        </>
      )}
      {choices && choices.branches.length > 0 && (
        <Field label={msg("prj.branch")} hint={msg("prj.branchHint")}>
          <Select value={form.branch} onChange={(e) => set({ branch: e.target.value })}>
            <option value="">{msg("prj.noBranch")}</option>
            {choices.branches.map((b) => (
              <option key={b.code} value={b.code}>
                {b.name}
              </option>
            ))}
          </Select>
        </Field>
      )}
    </ActionDialog>
  );
}
