"use client";

import { useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { AccountSelect, useTaxCodes } from "@/components/ledger/pickers";
import { QueryState } from "@/components/query-state";
import {
  AmountInput,
  Badge,
  Button,
  type Column,
  DataTable,
  EmptyState,
  Field,
  Input,
  PageHeader,
  StatusBadge,
  toast,
} from "@/components/ui";
import { useCan, useWorkspace } from "@/components/workspace/workspace";
import { setupApi } from "@/lib/api/ledger/finance";
import type { TaxCode } from "@/lib/api/types";
import { formatNumber, parseAmount } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";

const columns: Column<TaxCode>[] = [
  { accessorKey: "code", header: msg("ledger.col.code"), meta: { primary: true } },
  { accessorKey: "name", header: msg("ledger.col.name") },
  {
    accessorKey: "rate",
    header: msg("tax.rate"),
    meta: { numeric: true },
    cell: ({ row }) => `${formatNumber(row.original.rate)}%`,
  },
  { accessorKey: "outputAccountCode", header: msg("tax.output") },
  { accessorKey: "inputAccountCode", header: msg("tax.input") },
  {
    accessorKey: "status",
    header: msg("ledger.col.status"),
    cell: ({ row: { original: t } }) =>
      t.isActive ? <StatusBadge status={t.status} /> : <Badge>{msg("common.inactive")}</Badge>,
  },
];

export default function TaxCodesScreen() {
  const { open } = useWorkspace();
  const codes = useTaxCodes();
  const canEdit = useCan("fin.setup.edit");
  const [adding, setAdding] = useState(false);
  const show = (t: TaxCode) => open(`/ledger/setup/tax-codes/${encodeURIComponent(t.code)}`);
  return (
    <>
      <PageHeader
        title={msg("menu.fin.setup_tax_codes")}
        description={msg("tax.intro")}
        actions={canEdit && <Button onClick={() => setAdding(true)}>{msg("tax.new")}</Button>}
      />
      <QueryState query={codes}>
        {(rows) => (
          <DataTable
            label={msg("menu.fin.setup_tax_codes")}
            columns={columns}
            rows={rows}
            rowId={(t) => t.id}
            onRowClick={show}
            empty={<EmptyState title={msg("tax.empty")} />}
          />
        )}
      </QueryState>
      {adding && <TaxCodeDialog onClose={() => setAdding(false)} onSaved={show} />}
    </>
  );
}

/** Adds a tax code, or renames one: its rate never changes, so that old documents keep the tax they had. */
export function TaxCodeDialog({
  taxCode,
  onClose,
  onSaved,
}: {
  taxCode?: TaxCode;
  onClose: () => void;
  onSaved?: (taxCode: TaxCode) => void;
}) {
  const [form, setForm] = useState({
    code: "",
    name: taxCode?.name ?? "",
    rate: "",
    output: "",
    input: "",
  });
  const set = (patch: Partial<typeof form>) => setForm((f) => ({ ...f, ...patch }));
  const rate = parseAmount(form.rate);
  const taxed = rate > 0;
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={taxCode ? msg("party.edit", { name: taxCode.code }) : msg("tax.new")}
      description={taxCode && msg("approval.changeHint")}
      submitLabel={msg("tax.save")}
      action={() =>
        taxCode
          ? setupApi.renameTaxCode(taxCode.code, form.name.trim())
          : setupApi.createTaxCode({
              code: form.code.trim(),
              name: form.name.trim(),
              rate,
              outputAccountCode: (taxed && form.output) || null,
              inputAccountCode: (taxed && form.input) || null,
            })
      }
      refresh={[["ledger", "tax-codes"]]}
      onDone={(saved) => {
        toast.success(
          saved.status === "Pending"
            ? msg("doc.sentForApproval", { number: saved.code })
            : msg("party.saved", { name: saved.code }),
        );
        onSaved?.(saved);
      }}
    >
      {!taxCode && (
        <div className="grid grid-cols-2 gap-4">
          <Field label={msg("ledger.col.code")} required>
            <Input
              value={form.code}
              maxLength={20}
              onChange={(e) => set({ code: e.target.value.toUpperCase() })}
            />
          </Field>
          <Field label={msg("tax.ratePercent")} required>
            <AmountInput value={form.rate} onChange={(e) => set({ rate: e.target.value })} />
          </Field>
        </div>
      )}
      <Field label={msg("ledger.col.name")} required>
        <Input value={form.name} maxLength={100} onChange={(e) => set({ name: e.target.value })} />
      </Field>
      {!taxCode && taxed && (
        <>
          <Field label={msg("tax.output")} required hint={msg("tax.outputHint")}>
            <AccountSelect
              by="code"
              type="Liability"
              value={form.output}
              onChange={(output) => set({ output })}
            />
          </Field>
          <Field label={msg("tax.input")} required hint={msg("tax.inputHint")}>
            <AccountSelect
              by="code"
              type={["Asset", "Liability"]}
              value={form.input}
              onChange={(input) => set({ input })}
            />
          </Field>
        </>
      )}
      {!taxCode && <p className="text-muted text-sm">{msg("tax.fixedHint")}</p>}
    </ActionDialog>
  );
}
