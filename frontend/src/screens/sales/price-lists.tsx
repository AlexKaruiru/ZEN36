"use client";

import { useQuery } from "@tanstack/react-query";
import { useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { QueryState } from "@/components/query-state";
import {
  AmountInput,
  Badge,
  Button,
  Checkbox,
  type Column,
  DataTable,
  EmptyState,
  Field,
  Input,
  PageHeader,
  Select,
  Tabs,
  toast,
} from "@/components/ui";
import { useCan, useWorkspace } from "@/components/workspace/workspace";
import { type CustomerTerms, type PriceList, pricesApi } from "@/lib/api/sales/quotes";
import { formatNumber, parseAmount } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { ChoiceSelect, useChoices } from "./pickers";
import { paths } from "./shared";

const usePriceLists = () => useQuery({ queryKey: ["sales", "price-lists"], queryFn: pricesApi.lists });

export function PriceListBadge({ list }: { list: PriceList }) {
  if (list.isDefault) return <Badge tone="primary">{msg("price.default")}</Badge>;
  return (
    <Badge tone={list.isActive ? "success" : "neutral"}>
      {msg(list.isActive ? "common.active" : "common.inactive")}
    </Badge>
  );
}

const columns: Column<PriceList>[] = [
  { accessorKey: "code", header: msg("ledger.col.code"), meta: { primary: true } },
  { accessorKey: "name", header: msg("ledger.col.name") },
  { accessorKey: "currencyCode", header: msg("doc.currency") },
  { accessorKey: "customers", header: msg("price.customers"), meta: { numeric: true } },
  {
    accessorKey: "isActive",
    header: msg("ledger.col.status"),
    cell: ({ row }) => <PriceListBadge list={row.original} />,
  },
];

export default function PriceListsScreen() {
  const { open } = useWorkspace();
  const mayEdit = useCan("sales.prices.edit");
  const lists = usePriceLists();
  const [adding, setAdding] = useState(false);
  const show = (code: string) => open(`${paths.priceLists}/${encodeURIComponent(code)}`);
  return (
    <>
      <PageHeader
        title={msg("menu.sales.price_lists")}
        description={msg("price.intro")}
        actions={mayEdit && <Button onClick={() => setAdding(true)}>{msg("price.newList")}</Button>}
      />
      <Tabs
        tabs={[
          {
            id: "lists",
            label: msg("menu.sales.price_lists"),
            content: (
              <QueryState query={lists}>
                {(rows) => (
                  <DataTable
                    label={msg("menu.sales.price_lists")}
                    columns={columns}
                    rows={rows}
                    rowId={(l) => l.code}
                    onRowClick={(l) => show(l.code)}
                    searchable={rows.length > 10}
                    empty={<EmptyState title={msg("price.noLists")} />}
                  />
                )}
              </QueryState>
            ),
          },
          { id: "terms", label: msg("price.terms"), content: <Terms mayEdit={mayEdit} /> },
        ]}
      />
      {adding && <NewListDialog onClose={() => setAdding(false)} onSaved={show} />}
    </>
  );
}

function NewListDialog({ onClose, onSaved }: { onClose: () => void; onSaved: (code: string) => void }) {
  const { data: choices } = useChoices();
  const [form, setForm] = useState({
    code: "",
    name: "",
    currencyCode: null as string | null,
    isDefault: false,
  });
  const set = (patch: Partial<typeof form>) => setForm((f) => ({ ...f, ...patch }));
  const currencyCode = form.currencyCode ?? choices?.baseCurrencyCode ?? "";
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("price.newList")}
      submitLabel={msg("price.saveList")}
      action={() => pricesApi.create({ ...form, name: form.name.trim(), currencyCode })}
      refresh={[["sales"]]}
      onDone={({ list }) => {
        toast.success(msg("party.saved", { name: list.name }));
        onSaved(list.code);
      }}
    >
      <div className="grid grid-cols-2 gap-4">
        <Field label={msg("ledger.col.code")} required>
          <Input
            value={form.code}
            maxLength={20}
            pattern="[A-Z0-9_\-]+"
            onChange={(e) => set({ code: e.target.value.toUpperCase() })}
          />
        </Field>
        <Field label={msg("doc.currency")} required>
          <Input
            value={currencyCode}
            pattern="[A-Z]{3}"
            maxLength={3}
            title={msg("currency.codeHint")}
            onChange={(e) => set({ currencyCode: e.target.value.toUpperCase() })}
          />
        </Field>
      </div>
      <Field label={msg("ledger.col.name")} required>
        <Input value={form.name} maxLength={100} onChange={(e) => set({ name: e.target.value })} />
      </Field>
      <Checkbox
        label={msg("price.makeDefault")}
        checked={form.isDefault}
        onCheckedChange={(on) => set({ isDefault: on === true })}
      />
    </ActionDialog>
  );
}

/** Customers with a price list or a discount of their own; the others pay by the default list. */
function Terms({ mayEdit }: { mayEdit: boolean }) {
  const terms = useQuery({ queryKey: ["sales", "terms"], queryFn: pricesApi.terms });
  const customers = useChoices().data?.customers ?? [];
  const { data: lists = [] } = usePriceLists();
  const [changing, setChanging] = useState<CustomerTerms | "new" | null>(null);
  const nameOf = (code: string) => customers.find((c) => c.code === code)?.name ?? code;
  const termColumns: Column<CustomerTerms>[] = [
    {
      id: "customer",
      accessorFn: (t) => nameOf(t.customerCode),
      header: msg("ar.party"),
      meta: { primary: true },
    },
    { accessorKey: "customerCode", header: msg("ledger.col.code") },
    {
      id: "list",
      accessorFn: (t) => lists.find((l) => l.code === t.priceListCode)?.name ?? msg("price.defaultList"),
      header: msg("price.list"),
    },
    {
      accessorKey: "discountPercent",
      header: msg("doc.discount"),
      meta: { numeric: true },
      cell: ({ row }) => formatNumber(row.original.discountPercent),
    },
  ];
  return (
    <div className="space-y-4">
      {mayEdit && (
        <Button variant="secondary" onClick={() => setChanging("new")}>
          {msg("price.newTerms")}
        </Button>
      )}
      <QueryState query={terms}>
        {(rows) => (
          <DataTable
            label={msg("price.terms")}
            columns={termColumns}
            rows={rows}
            rowId={(t) => t.customerCode}
            onRowClick={mayEdit ? setChanging : undefined}
            empty={<EmptyState title={msg("price.noTerms")} />}
          />
        )}
      </QueryState>
      {changing && (
        <TermsDialog
          terms={changing === "new" ? null : changing}
          lists={lists.filter((l) => l.isActive)}
          nameOf={nameOf}
          onClose={() => setChanging(null)}
        />
      )}
    </div>
  );
}

function TermsDialog({
  terms,
  lists,
  nameOf,
  onClose,
}: {
  terms: CustomerTerms | null;
  lists: PriceList[];
  nameOf: (code: string) => string;
  onClose: () => void;
}) {
  const [customer, setCustomer] = useState(terms?.customerCode ?? "");
  const [list, setList] = useState(terms?.priceListCode ?? "");
  const [discount, setDiscount] = useState(terms ? String(terms.discountPercent) : "");
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={terms ? nameOf(terms.customerCode) : msg("price.newTerms")}
      description={msg("price.termsBody")}
      submitLabel={msg("price.saveTerms")}
      action={() =>
        pricesApi.setTerms(customer, {
          priceListCode: list || null,
          discountPercent: discount ? parseAmount(discount) : 0,
        })
      }
      refresh={[["sales"]]}
      onDone={(t) => toast.success(msg("party.saved", { name: nameOf(t.customerCode) }))}
    >
      {!terms && (
        <Field label={msg("ar.party")} required>
          <ChoiceSelect of="customers" value={customer} onChange={setCustomer} />
        </Field>
      )}
      <Field label={msg("price.list")}>
        <Select value={list} onChange={(e) => setList(e.target.value)}>
          <option value="">{msg("price.defaultList")}</option>
          {lists.map((l) => (
            <option key={l.code} value={l.code}>
              {l.name} ({l.currencyCode})
            </option>
          ))}
        </Select>
      </Field>
      <Field label={msg("doc.discount")} hint={msg("price.discountHint")} className="max-w-40">
        <AmountInput value={discount} onChange={(e) => setDiscount(e.target.value)} />
      </Field>
    </ActionDialog>
  );
}
