"use client";

import { useQuery } from "@tanstack/react-query";
import { useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { ChangeApproval } from "@/components/approval-actions";
import { useCurrencies } from "@/components/ledger/pickers";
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
  Section,
  Select,
  StatusBadge,
  toast,
} from "@/components/ui";
import { useCan } from "@/components/workspace/workspace";
import { type ExchangeRate, setupApi } from "@/lib/api/ledger/finance";
import type { Currency } from "@/lib/api/types";
import { formatDate, formatNumber, parseAmount, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";

export default function CurrenciesScreen() {
  const currencies = useCurrencies();
  const canEdit = useCan("fin.setup.edit");
  const [adding, setAdding] = useState(false);
  const [changing, setChanging] = useState<Currency | null>(null);

  const columns: Column<Currency>[] = [
    { accessorKey: "code", header: msg("ledger.col.code"), meta: { primary: true } },
    { accessorKey: "name", header: msg("ledger.col.name") },
    { accessorKey: "decimalPlaces", header: msg("currency.decimals"), meta: { numeric: true } },
    {
      accessorKey: "isActive",
      header: msg("ledger.col.status"),
      cell: ({ row: { original: c } }) =>
        c.isBase ? (
          <Badge tone="primary">{msg("currency.base")}</Badge>
        ) : (
          <Badge tone={c.isActive ? "success" : "neutral"}>
            {msg(c.isActive ? "common.active" : "common.inactive")}
          </Badge>
        ),
    },
  ];
  if (canEdit) {
    columns.push({
      id: "action",
      header: msg("common.action"),
      enableSorting: false,
      cell: ({ row: { original: c } }) =>
        !c.isBase && (
          <Button
            variant="secondary"
            size="sm"
            aria-label={msg(c.isActive ? "currency.deactivateOne" : "currency.activateOne", { code: c.code })}
            onClick={() => setChanging(c)}
          >
            {msg(c.isActive ? "common.deactivate" : "common.activate")}
          </Button>
        ),
    });
  }

  return (
    <>
      <PageHeader
        title={msg("menu.fin.setup_currencies")}
        description={msg("currency.intro")}
        actions={
          canEdit && currencies.data && <Button onClick={() => setAdding(true)}>{msg("currency.new")}</Button>
        }
      />
      <QueryState query={currencies}>
        {(all) => (
          <div className="space-y-8">
            <DataTable
              label={msg("menu.fin.setup_currencies")}
              columns={columns}
              rows={all}
              rowId={(c) => c.id}
              searchable={all.length > 10}
              empty={<EmptyState title={msg("currency.empty")} />}
            />
            {all.some((c) => !c.isBase) && <Rates currencies={all} canEdit={canEdit} />}
            {adding && <NewCurrency first={all.length === 0} onClose={() => setAdding(false)} />}
          </div>
        )}
      </QueryState>
      {changing && (
        <ActionDialog
          open
          onClose={() => setChanging(null)}
          title={msg(changing.isActive ? "party.deactivateTitle" : "party.activateTitle", {
            name: changing.code,
          })}
          description={msg(changing.isActive ? "currency.deactivateBody" : "currency.activateBody")}
          submitLabel={msg(changing.isActive ? "common.deactivate" : "common.activate")}
          action={() => setupApi.setCurrencyActive(changing.code, !changing.isActive)}
          refresh={[["ledger", "currencies"]]}
          onDone={(c) => toast.success(msg("party.saved", { name: c.code }))}
        />
      )}
    </>
  );
}

/** The first currency is the one the books are kept in; that never changes. */
function NewCurrency({ first, onClose }: { first: boolean; onClose: () => void }) {
  const [form, setForm] = useState({ code: "", name: "", decimalPlaces: "2" });
  const set = (patch: Partial<typeof form>) => setForm((f) => ({ ...f, ...patch }));
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("currency.new")}
      description={msg(first ? "currency.firstHint" : "currency.fixedHint")}
      submitLabel={msg("currency.save")}
      action={() =>
        setupApi.createCurrency({
          code: form.code,
          name: form.name.trim(),
          decimalPlaces: Number(form.decimalPlaces),
          isBase: first,
        })
      }
      refresh={[["ledger", "currencies"]]}
      onDone={(c) => toast.success(msg("party.saved", { name: c.code }))}
    >
      <div className="grid grid-cols-2 gap-4">
        <Field label={msg("ledger.col.code")} required hint={msg("currency.codeHint")}>
          <Input
            value={form.code}
            pattern="[A-Z]{3}"
            maxLength={3}
            title={msg("currency.codeHint")}
            onChange={(e) => set({ code: e.target.value.toUpperCase() })}
          />
        </Field>
        <Field label={msg("currency.decimals")} required>
          <Select value={form.decimalPlaces} onChange={(e) => set({ decimalPlaces: e.target.value })}>
            {[0, 1, 2, 3, 4].map((n) => (
              <option key={n}>{n}</option>
            ))}
          </Select>
        </Field>
      </div>
      <Field label={msg("ledger.col.name")} required>
        <Input value={form.name} maxLength={100} onChange={(e) => set({ name: e.target.value })} />
      </Field>
    </ActionDialog>
  );
}

function Rates({ currencies, canEdit }: { currencies: Currency[]; canEdit: boolean }) {
  const [currency, setCurrency] = useState("");
  const [dialog, setDialog] = useState<ExchangeRate | "new" | null>(null);
  const base = currencies.find((c) => c.isBase)?.code ?? "";
  const foreign = currencies.filter((c) => !c.isBase);
  const rates = useQuery({
    queryKey: ["ledger", "exchange-rates", currency],
    queryFn: () => setupApi.rates(currency),
  });
  const columns: Column<ExchangeRate>[] = [
    { accessorKey: "currencyCode", header: msg("doc.currency"), meta: { primary: true } },
    {
      accessorKey: "rateDate",
      header: msg("rate.from"),
      cell: ({ row }) => formatDate(row.original.rateDate),
    },
    {
      accessorKey: "rate",
      header: msg("rate.inBase", { base }),
      meta: { numeric: true },
      cell: ({ row }) => formatNumber(row.original.rate),
    },
    {
      accessorKey: "status",
      header: msg("ledger.col.status"),
      cell: ({ row }) => <StatusBadge status={row.original.status} />,
    },
    {
      accessorKey: "changedBy",
      header: msg("approval.enteredBy"),
    },
    {
      id: "action",
      header: msg("common.action"),
      enableSorting: false,
      cell: ({ row: { original: r } }) => (
        <div className="flex flex-wrap items-center gap-2">
          {canEdit && (
            <Button variant="secondary" size="sm" onClick={() => setDialog(r)}>
              {msg("rate.correct")}
            </Button>
          )}
          <ChangeApproval
            name={`${r.currencyCode} ${formatDate(r.rateDate)}`}
            record={r}
            permission="fin.setup.approve"
            effect={msg("rate.approveEffect")}
            size="sm"
            decide={(decision, remarks) => setupApi.decideRate(r.id, decision, remarks)}
            refresh={[["ledger", "exchange-rates"]]}
          />
        </div>
      ),
    },
  ];
  return (
    <Section
      title={msg("rate.title")}
      actions={canEdit && <Button onClick={() => setDialog("new")}>{msg("rate.new")}</Button>}
    >
      <QueryState query={rates}>
        {(rows) => (
          <DataTable
            label={msg("rate.title")}
            columns={columns}
            rows={rows}
            rowId={(r) => r.id}
            searchable={false}
            toolbar={
              foreign.length > 1 && (
                <Select
                  aria-label={msg("doc.currency")}
                  value={currency}
                  onChange={(e) => setCurrency(e.target.value)}
                >
                  <option value="">{msg("rate.anyCurrency")}</option>
                  {foreign.map((c) => (
                    <option key={c.id}>{c.code}</option>
                  ))}
                </Select>
              )
            }
            empty={<EmptyState title={msg("rate.empty")} description={msg("rate.emptyBody")} />}
          />
        )}
      </QueryState>
      {dialog && (
        <RateDialog
          rate={dialog === "new" ? undefined : dialog}
          currencies={foreign.filter((c) => c.isActive)}
          base={base}
          onClose={() => setDialog(null)}
        />
      )}
    </Section>
  );
}

function RateDialog({
  rate,
  currencies,
  base,
  onClose,
}: {
  rate?: ExchangeRate;
  currencies: Currency[];
  base: string;
  onClose: () => void;
}) {
  const [form, setForm] = useState({
    currencyCode: rate?.currencyCode ?? currencies[0]?.code ?? "",
    rateDate: rate?.rateDate ?? today(),
    rate: rate ? String(rate.rate) : "",
  });
  const set = (patch: Partial<typeof form>) => setForm((f) => ({ ...f, ...patch }));
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={
        rate
          ? msg("rate.correctOne", { currency: rate.currencyCode, day: formatDate(rate.rateDate) })
          : msg("rate.new")
      }
      description={msg(rate ? "rate.correctBody" : "rate.newBody")}
      submitLabel={msg("rate.save")}
      action={() =>
        rate
          ? setupApi.correctRate(rate.id, parseAmount(form.rate))
          : setupApi.createRate({ ...form, rate: parseAmount(form.rate) })
      }
      refresh={[["ledger", "exchange-rates"]]}
      onDone={(saved) => {
        const name = `${saved.currencyCode} ${formatDate(saved.rateDate)}`;
        toast.success(
          saved.status === "Pending"
            ? msg("doc.sentForApproval", { number: name })
            : msg("party.saved", { name }),
        );
      }}
    >
      {!rate && (
        <div className="grid grid-cols-2 gap-4">
          <Field label={msg("doc.currency")} required>
            <Select value={form.currencyCode} onChange={(e) => set({ currencyCode: e.target.value })}>
              {currencies.map((c) => (
                <option key={c.id}>{c.code}</option>
              ))}
            </Select>
          </Field>
          <Field label={msg("rate.from")} required>
            <Input type="date" value={form.rateDate} onChange={(e) => set({ rateDate: e.target.value })} />
          </Field>
        </div>
      )}
      <Field label={msg("rate.one", { currency: form.currencyCode, base })} required>
        <AmountInput value={form.rate} onChange={(e) => set({ rate: e.target.value })} />
      </Field>
    </ActionDialog>
  );
}
