"use client";

import { useEffect, useState } from "react";
import { ActiveBadge, SetActiveDialog } from "@/components/active-status";
import { QueryState } from "@/components/query-state";
import {
  Alert,
  Badge,
  Button,
  Card,
  CardBody,
  type Column,
  DataTable,
  EmptyState,
  Facts,
  PageHeader,
} from "@/components/ui";
import { useCan, useScreenTab } from "@/components/workspace/workspace";
import { type PayItem, type PayItemRate, payrollApi } from "@/lib/api/hr/payroll";
import { formatDate, formatMoney, formatNumber } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { PayItemDialog } from "./pay-item-dialog";
import { RateDialog } from "./rate-dialog";
import { lacksRate, rateOn, rateText, refresh, useAccountLabel, usePayItems } from "./shared";

export default function PayItemScreen() {
  const code = useScreenTab().params.code ?? "";
  const items = usePayItems();
  return (
    <QueryState query={items}>
      {(all) => {
        const item = all.find((i) => i.code === code);
        return item ? <PayItemPage item={item} /> : <EmptyState title={msg("pay.item.notFound", { code })} />;
      }}
    </QueryState>
  );
}

/** "0.00 to 24,000.00: 10%", one line each. */
function Bands({ rate }: { rate: PayItemRate }) {
  return (
    <ul className="space-y-0.5 tabular-nums">
      {rate.bands.map((b, i) => {
        const next = rate.bands[i + 1];
        const percent = formatNumber(b.rate);
        return (
          <li key={b.from}>
            {next
              ? msg("pay.band", { from: formatMoney(b.from), to: formatMoney(next.from), rate: percent })
              : msg("pay.lastBand", { from: formatMoney(b.from), rate: percent })}
          </li>
        );
      })}
    </ul>
  );
}

function PayItemPage({ item }: { item: PayItem }) {
  const { setTitle } = useScreenTab();
  useEffect(() => setTitle(item.name), [setTitle, item.name]);
  const canEdit = useCan("hr.pay_items.edit");
  const account = useAccountLabel();
  const [doing, setDoing] = useState<"edit" | "rate" | "switch" | null>(null);
  const close = () => setDoing(null);
  const hasRates = item.method !== "Fixed";
  const current = rateOn(item);
  const columns: Column<PayItemRate>[] = [
    {
      accessorKey: "effectiveFrom",
      header: msg("pay.from"),
      meta: { primary: true },
      cell: ({ row: { original: r } }) => (
        <span className="flex items-center gap-2">
          {formatDate(r.effectiveFrom)}
          {r === current && <Badge tone="success">{msg("pay.now")}</Badge>}
        </span>
      ),
    },
    {
      id: "rate",
      accessorFn: (r) => rateText(item, r),
      header: msg("pay.rate"),
      enableSorting: false,
      cell: ({ row: { original: r } }) => (r.bands.length ? <Bands rate={r} /> : rateText(item, r)),
    },
  ];
  if (item.method === "Bands") {
    for (const key of ["relief", "cap"] as const) {
      columns.push({
        id: key,
        accessorFn: (r) => r[key],
        header: msg(`pay.${key}`),
        enableSorting: false,
        meta: { numeric: true },
        cell: ({ row }) => {
          const amount = row.original[key];
          return amount === null ? "" : formatMoney(amount);
        },
      });
    }
  }
  return (
    <>
      <PageHeader
        title={
          <span className="flex items-center gap-3">
            {item.name}
            <ActiveBadge isActive={item.isActive} />
          </span>
        }
        description={item.code}
        actions={
          canEdit && (
            <>
              <Button variant="secondary" onClick={() => setDoing("switch")}>
                {msg(item.isActive ? "common.deactivate" : "common.activate")}
              </Button>
              <Button variant="secondary" onClick={() => setDoing("edit")}>
                {msg("common.edit")}
              </Button>
              {hasRates && <Button onClick={() => setDoing("rate")}>{msg("pay.rate.new")}</Button>}
            </>
          )
        }
      />
      <div className="space-y-6">
        {lacksRate(item) && (
          <Alert tone="warning" title={msg("pay.noRate")}>
            {msg("pay.noRateBody")}
          </Alert>
        )}
        <Card>
          <CardBody>
            <Facts
              items={[
                { label: msg("pay.kind"), value: msg(`pay.kind.${item.kind}`) },
                { label: msg("pay.how"), value: msg(`pay.method.${item.method}`) },
                {
                  label: msg("pay.basis"),
                  value: hasRates && item.method !== "Flat" && msg(`pay.basisOption.${item.basis}`),
                },
                { label: msg("pay.who"), value: msg(item.appliesToAll ? "pay.everyone" : "pay.chosen") },
                {
                  label: msg("pay.tax"),
                  value:
                    (item.kind === "Earning" && msg(item.taxable ? "pay.taxed" : "pay.untaxed")) ||
                    (item.reducesTaxable && msg("pay.beforeTax")),
                },
                { label: msg("pay.forTax"), value: item.tax && msg(`pay.forTax.${item.tax}`) },
                { label: msg("pay.expenseAccount"), value: account(item.expenseAccountCode) },
                { label: msg("pay.liabilityAccount"), value: account(item.liabilityAccountCode) },
                { label: msg("pay.order"), value: String(item.sequence) },
              ]}
            />
          </CardBody>
        </Card>
        {hasRates && (
          <DataTable
            label={msg("pay.rates")}
            columns={columns}
            rows={[...item.rates].reverse()}
            rowId={(r) => r.effectiveFrom}
            searchable={false}
            empty={<EmptyState title={msg("pay.noRate")} />}
          />
        )}
      </div>
      {doing === "edit" && <PayItemDialog item={item} onClose={close} />}
      {doing === "rate" && <RateDialog item={item} onClose={close} />}
      {doing === "switch" && (
        <SetActiveDialog
          record={item}
          effect={msg(item.isActive ? "pay.item.deactivateBody" : "pay.item.activateBody")}
          action={(isActive) => payrollApi.setPayItemActive(item.code, isActive)}
          refresh={refresh}
          onClose={close}
        />
      )}
    </>
  );
}
