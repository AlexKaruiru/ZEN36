"use client";

import { useQuery } from "@tanstack/react-query";
import { useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { ChoiceSelect } from "@/components/choice-select";
import { QueryState } from "@/components/query-state";
import {
  AmountInput,
  Button,
  type Column,
  DataTable,
  EmptyState,
  Field,
  Input,
  Section,
  Select,
  TextLink,
  toast,
} from "@/components/ui";
import { ScreenLink, useCan } from "@/components/workspace/workspace";
import { type FeeTarget, type LegalFee, legalApi } from "@/lib/api/legal/legal";
import { formatDate, formatMoney, parseAmount, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { refresh, useChoices } from "./shared";

/** Lawyers' invoices for one case or contract. Each is a supplier bill in Payables. */
export function Fees({ target }: { target: FeeTarget }) {
  const canAdd = useCan("legal.fees.create");
  const seesBills = useCan("fin.ap.view");
  const [adding, setAdding] = useState(false);
  const fees = useQuery({ queryKey: ["legal", "fees", target], queryFn: () => legalApi.fees(target) });
  const columns: Column<LegalFee>[] = [
    { accessorKey: "description", header: msg("legal.fee.for"), meta: { primary: true } },
    { accessorKey: "number", header: msg("ledger.col.number") },
    { accessorKey: "supplierCode", header: msg("legal.fee.lawyer") },
    { accessorKey: "supplierInvoiceNumber", header: msg("legal.fee.invoiceNumber") },
    {
      accessorKey: "invoiceDate",
      header: msg("ledger.journal.date"),
      cell: ({ row }) => formatDate(row.original.invoiceDate),
    },
    {
      accessorKey: "billNumber",
      header: msg("legal.fee.bill"),
      cell: ({ row: { original: f } }) =>
        seesBills ? (
          <TextLink asChild>
            <ScreenLink href={`/ledger/payables/bills/${f.billId}`}>{f.billNumber}</ScreenLink>
          </TextLink>
        ) : (
          f.billNumber
        ),
    },
    {
      accessorKey: "grossTotal",
      header: msg("legal.fee.withTax"),
      meta: { numeric: true },
      cell: ({ row }) => formatMoney(row.original.grossTotal),
    },
  ];
  return (
    <Section
      title={msg("legal.fees")}
      actions={
        canAdd && (
          <Button variant="secondary" size="sm" onClick={() => setAdding(true)}>
            {msg("legal.fee.new")}
          </Button>
        )
      }
    >
      <QueryState query={fees}>
        {(all) => (
          <DataTable
            label={msg("legal.fees")}
            columns={columns}
            rows={all}
            rowId={(f) => f.id}
            searchable={false}
            empty={<EmptyState title={msg("legal.fees.empty")} />}
          />
        )}
      </QueryState>
      {adding && <FeeDialog target={target} onClose={() => setAdding(false)} />}
    </Section>
  );
}

function FeeDialog({ target, onClose }: { target: FeeTarget; onClose: () => void }) {
  const { data: choices } = useChoices();
  const [form, setForm] = useState({
    supplier: "",
    invoice: "",
    date: today(),
    description: "",
    amount: "",
    account: null as string | null,
    tax: "",
  });
  const set = (patch: Partial<typeof form>) => setForm((f) => ({ ...f, ...patch }));
  const account = form.account ?? choices?.feesAccountCode ?? "";
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("legal.fee.new")}
      description={msg("legal.fee.body")}
      submitLabel={msg("legal.fee.save")}
      disabled={!form.supplier || !account}
      action={() =>
        legalApi.addFee({
          ...target,
          supplierCode: form.supplier,
          supplierInvoiceNumber: form.invoice.trim(),
          invoiceDate: form.date,
          description: form.description.trim(),
          amount: parseAmount(form.amount),
          expenseAccountCode: account,
          taxCode: form.tax || null,
        })
      }
      refresh={[...refresh, ["ledger"]]}
      onDone={(saved) => toast.success(msg("legal.fee.saved", { bill: saved.billNumber }))}
    >
      <Field label={msg("legal.fee.lawyer")} required hint={msg("legal.fee.lawyerHint")}>
        <ChoiceSelect
          options={choices?.suppliers}
          placeholder={msg("legal.fee.pickLawyer")}
          value={form.supplier}
          onChange={(supplier) => set({ supplier })}
        />
      </Field>
      <div className="grid gap-4 sm:grid-cols-2">
        <Field label={msg("legal.fee.invoiceNumber")} required>
          <Input
            value={form.invoice}
            maxLength={50}
            autoComplete="off"
            onChange={(e) => set({ invoice: e.target.value })}
          />
        </Field>
        <Field label={msg("ledger.journal.date")} required>
          <Input type="date" value={form.date} onChange={(e) => set({ date: e.target.value })} />
        </Field>
      </div>
      <Field label={msg("legal.fee.for")} required>
        <Input
          value={form.description}
          maxLength={200}
          onChange={(e) => set({ description: e.target.value })}
        />
      </Field>
      <div className="grid gap-4 sm:grid-cols-2">
        <Field label={msg("legal.fee.amount")} required>
          <AmountInput value={form.amount} onChange={(e) => set({ amount: e.target.value })} />
        </Field>
        <Field label={msg("doc.taxCode")}>
          <Select value={form.tax} onChange={(e) => set({ tax: e.target.value })}>
            <option value="">{msg("common.none")}</option>
            {choices?.taxCodes.map((t) => (
              <option key={t.code} value={t.code}>
                {t.name}
              </option>
            ))}
          </Select>
        </Field>
      </div>
      <Field label={msg("legal.fee.account")} required>
        <ChoiceSelect
          codeFirst
          options={choices?.expenseAccounts}
          placeholder={msg("ledger.journal.pickAccount")}
          value={account}
          onChange={(code) => set({ account: code })}
        />
      </Field>
    </ActionDialog>
  );
}
