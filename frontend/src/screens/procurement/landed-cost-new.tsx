"use client";

import { useQuery, useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { AddLine, RemoveLine } from "@/components/line-buttons";
import { ProblemMessage } from "@/components/problem-message";
import { QueryState } from "@/components/query-state";
import {
  AmountInput,
  Button,
  Card,
  CardBody,
  CardFooter,
  Combobox,
  EmptyState,
  Field,
  Input,
  PageHeader,
  Section,
  Select,
  toast,
} from "@/components/ui";
import { useSubmit } from "@/components/use-submit";
import { useScreenTab, useWorkspace } from "@/components/workspace/workspace";
import {
  type CostBasis,
  type GoodsReceipt,
  type LandedCostItem,
  type LandedCostRequest,
  purchasingApi,
} from "@/lib/api/procurement/purchasing";
import { formatDate, formatMoney, parseAmount, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { LandedItems } from "./landed-items";
import { paths } from "./shared";

const bases: CostBasis[] = ["Value", "Quantity", "Weight"];

interface CostLine {
  key: number;
  description: string;
  amount: string;
  basis: CostBasis;
  itemCode: string;
}
const emptyCost = (key = 1): CostLine => ({ key, description: "", amount: "", basis: "Value", itemCode: "" });

export default function NewLandedCostScreen() {
  const receipts = useQuery({ queryKey: ["proc", "receipts"], queryFn: () => purchasingApi.receipts() });
  return (
    <>
      <PageHeader title={msg("landed.new")} description={msg("landed.new.intro")} />
      <QueryState query={receipts}>
        {(all) => {
          const usable = all.filter((r) => r.postedAt && r.lines.some((l) => l.itemCode));
          return usable.length > 0 ? (
            <LandedCostForm receipts={usable} />
          ) : (
            <EmptyState title={msg("landed.noReceipts")} />
          );
        }}
      </QueryState>
    </>
  );
}

function LandedCostForm({ receipts }: { receipts: GoodsReceipt[] }) {
  const { params, setUnsaved, close } = useScreenTab();
  const { open } = useWorkspace();
  const queries = useQueryClient();
  const saving = useSubmit();
  const sharing = useSubmit();
  const [chosen, setChosen] = useState(() => receipts.filter((r) => r.id === params.id));
  const [date, setDate] = useState(today);
  const [reference, setReference] = useState("");
  const [notes, setNotes] = useState("");
  const [costs, setCosts] = useState([emptyCost()]);
  const [shares, setShares] = useState<{ of: string; items: LandedCostItem[] }>();

  const items = new Map(
    chosen.flatMap((r) => r.lines).flatMap((l) => (l.itemCode ? [[l.itemCode, l.description] as const] : [])),
  );
  const update = (key: number, patch: Partial<CostLine>) => {
    setCosts(costs.map((c) => (c.key === key ? { ...c, ...patch } : c)));
    setUnsaved(true);
  };
  const choose = (next: GoodsReceipt[]) => {
    setChosen(next);
    setUnsaved(true);
  };
  const total = costs.reduce((sum, c) => sum + (parseAmount(c.amount) || 0), 0);
  const request: LandedCostRequest = {
    receiptIds: chosen.map((r) => r.id),
    date,
    reference: reference || null,
    notes: notes || null,
    costs: costs.map((c) => ({
      description: c.description.trim(),
      amount: parseAmount(c.amount) || 0,
      basis: c.basis,
      itemCode: items.has(c.itemCode) ? c.itemCode : null,
    })),
  };
  const complete = chosen.length > 0 && request.costs.every((c) => c.description && c.amount > 0);
  // Shares of what was typed before a change are not shown.
  const of = JSON.stringify([request.receiptIds, request.costs]);

  const showShares = sharing.run(async () => {
    setShares({ of, items: await purchasingApi.previewLandedCost(request) });
  });
  const save = saving.run(async () => {
    const saved = await purchasingApi.createLandedCost(request);
    for (const queryKey of [["proc"], ["inv"], ["ledger"]]) queries.invalidateQueries({ queryKey });
    if (saved.status === "Pending") toast.success(msg("doc.sentForApproval", { number: saved.number }));
    else if (saved.postedAt) toast.success(msg("landed.saved", { number: saved.number }));
    setUnsaved(false);
    close();
    open(`${paths.landedCosts}/${saved.id}`);
  });

  return (
    <Card>
      <form onSubmit={save}>
        <CardBody className="space-y-8">
          <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-[1fr_1fr_2fr]">
            <Field label={msg("ledger.journal.date")} required hint={msg("landed.dateHint")}>
              <Input
                type="date"
                min={chosen
                  .map((r) => r.date)
                  .sort()
                  .at(-1)}
                value={date}
                onChange={(e) => setDate(e.target.value)}
              />
            </Field>
            <Field label={msg("ledger.journal.reference")} hint={msg("landed.referenceHint")}>
              <Input value={reference} maxLength={50} onChange={(e) => setReference(e.target.value)} />
            </Field>
            <Field label={msg("doc.notes")}>
              <Input value={notes} maxLength={500} onChange={(e) => setNotes(e.target.value)} />
            </Field>
          </div>

          <Section title={msg("menu.proc.goods_receipts")}>
            <div className="space-y-3">
              {chosen.length > 0 && (
                <ul className="divide-y divide-line rounded-lg border border-line">
                  {chosen.map((r) => (
                    <li key={r.id} className="flex items-center gap-3 px-3 py-2 text-sm">
                      <span className="font-medium">{r.number}</span>
                      <span className="min-w-0 flex-1 truncate text-muted">
                        {[r.orderNumber, formatDate(r.date), ...r.lines.map((l) => l.description)].join(", ")}
                      </span>
                      <Button
                        variant="ghost"
                        size="sm"
                        aria-label={msg("landed.removeReceipt", { number: r.number })}
                        onClick={() => choose(chosen.filter((c) => c !== r))}
                      >
                        {msg("common.remove")}
                      </Button>
                    </li>
                  ))}
                </ul>
              )}
              {chosen.length < 20 && (
                <Combobox
                  aria-label={msg("landed.addReceipt")}
                  className="sm:max-w-md"
                  placeholder={msg("landed.addReceipt")}
                  value=""
                  onChange={(id) => choose([...chosen, ...receipts.filter((r) => r.id === id)])}
                  options={receipts
                    .filter(
                      (r) =>
                        !chosen.includes(r) && (!chosen[0] || r.warehouseCode === chosen[0].warehouseCode),
                    )
                    .map((r) => ({
                      value: r.id,
                      label: `${r.number}, ${r.lines.map((l) => l.description).join(", ")}`,
                      hint: r.orderNumber,
                    }))}
                />
              )}
              <p className="text-muted text-sm">{msg("landed.oneWarehouse")}</p>
            </div>
          </Section>

          <Section title={msg("landed.costs")}>
            <ul className="space-y-4">
              {costs.map((cost, i) => (
                <li
                  key={cost.key}
                  className="grid grid-cols-2 items-end gap-3 border-line border-b pb-4 lg:grid-cols-[2fr_9rem_10rem_1fr_2.25rem]"
                >
                  <Field label={msg("landed.cost")} required className="col-span-2 lg:col-span-1">
                    <Input
                      value={cost.description}
                      maxLength={200}
                      placeholder={msg("landed.costHint")}
                      onChange={(e) => update(cost.key, { description: e.target.value })}
                    />
                  </Field>
                  <Field label={msg("doc.amount")} required>
                    <AmountInput
                      value={cost.amount}
                      onChange={(e) => update(cost.key, { amount: e.target.value })}
                    />
                  </Field>
                  <Field label={msg("landed.sharedBy")}>
                    <Select
                      value={cost.basis}
                      onChange={(e) => update(cost.key, { basis: e.target.value as CostBasis })}
                    >
                      {bases.map((b) => (
                        <option key={b} value={b}>
                          {msg(`landed.basis.${b}`)}
                        </option>
                      ))}
                    </Select>
                  </Field>
                  <Field label={msg("landed.onlyFor")}>
                    <Select
                      value={items.has(cost.itemCode) ? cost.itemCode : ""}
                      onChange={(e) => update(cost.key, { itemCode: e.target.value })}
                    >
                      <option value="">{msg("landed.allItems")}</option>
                      {[...items].map(([code, name]) => (
                        <option key={code} value={code}>
                          {name}
                        </option>
                      ))}
                    </Select>
                  </Field>
                  <RemoveLine
                    line={i + 1}
                    disabled={costs.length === 1}
                    onClick={() => setCosts(costs.filter((c) => c !== cost))}
                    className="justify-self-end"
                  />
                </li>
              ))}
            </ul>
            <div className="mt-4 flex flex-wrap items-center justify-between gap-4">
              <AddLine onClick={() => setCosts([...costs, emptyCost((costs.at(-1)?.key ?? 0) + 1)])} />
              <p className="font-semibold text-sm tabular-nums">
                {msg("ledger.col.total")} <span className="ml-6">{formatMoney(total)}</span>
              </p>
            </div>
            <p className="mt-2 text-muted text-sm">{msg("landed.taxHint")}</p>
          </Section>

          {shares?.of === of && (
            <Section title={msg("landed.items")}>
              <LandedItems items={shares.items} />
            </Section>
          )}
          <ProblemMessage problem={saving.problem ?? sharing.problem} />
        </CardBody>
        <CardFooter>
          <Button variant="secondary" loading={sharing.busy} disabled={!complete} onClick={showShares}>
            {msg("landed.showShares")}
          </Button>
          <Button type="submit" loading={saving.busy} disabled={!complete}>
            {msg("landed.save")}
          </Button>
        </CardFooter>
      </form>
    </Card>
  );
}
