"use client";

import { useQuery, useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { ProblemMessage } from "@/components/problem-message";
import { QueryState } from "@/components/query-state";
import {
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
  toast,
} from "@/components/ui";
import { useSubmit } from "@/components/use-submit";
import { useScreenTab, useWorkspace } from "@/components/workspace/workspace";
import {
  type GoodsReceipt,
  type LandedCostItem,
  type LandedCostRequest,
  purchasingApi,
  type Shipment,
} from "@/lib/api/procurement/purchasing";
import { formatDate, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { CostLines, costLines, costsComplete, emptyCost, toCosts } from "./cost-lines";
import { LandedItems } from "./landed-items";
import { paths } from "./shared";

export default function NewLandedCostScreen() {
  const { shipment = "" } = useScreenTab().params;
  const needed = useQuery({
    queryKey: ["proc", "receipts", { withShipment: shipment }],
    queryFn: async () => ({
      receipts: await purchasingApi.receipts(),
      shipment: shipment ? await purchasingApi.shipment(shipment) : undefined,
    }),
  });
  return (
    <>
      <PageHeader title={msg("landed.new")} description={msg("landed.new.intro")} />
      <QueryState query={needed}>
        {(all) => {
          const usable = all.receipts.filter((r) => r.postedAt && r.lines.some((l) => l.itemCode));
          return usable.length > 0 ? (
            <LandedCostForm receipts={usable} shipment={all.shipment} />
          ) : (
            <EmptyState title={msg("landed.noReceipts")} />
          );
        }}
      </QueryState>
    </>
  );
}

/** What came with a shipment starts with all of its goods in one warehouse, and with the costs that were expected. */
function startOf(receipts: GoodsReceipt[], shipment?: Shipment) {
  const came = receipts.filter((r) => shipment && r.shipmentId === shipment.id);
  return came.filter((r) => r.warehouseCode === came[0]?.warehouseCode).slice(0, 20);
}

function LandedCostForm({ receipts, shipment }: { receipts: GoodsReceipt[]; shipment?: Shipment }) {
  const { params, setUnsaved, close } = useScreenTab();
  const { open } = useWorkspace();
  const queries = useQueryClient();
  const saving = useSubmit();
  const sharing = useSubmit();
  const [chosen, setChosen] = useState(() =>
    shipment ? startOf(receipts, shipment) : receipts.filter((r) => r.id === params.id),
  );
  const [date, setDate] = useState(today);
  const [reference, setReference] = useState(shipment?.transportNumber ?? "");
  const [notes, setNotes] = useState("");
  const [costs, setCosts] = useState(() =>
    shipment?.costs.length && shipment.landedCosts.length === 0 ? costLines(shipment.costs) : [emptyCost()],
  );
  const [shares, setShares] = useState<{ of: string; items: LandedCostItem[] }>();

  const items = new Map(
    chosen.flatMap((r) => r.lines).flatMap((l) => (l.itemCode ? [[l.itemCode, l.description] as const] : [])),
  );
  const choose = (next: GoodsReceipt[]) => {
    setChosen(next);
    setUnsaved(true);
  };
  const request: LandedCostRequest = {
    receiptIds: chosen.map((r) => r.id),
    date,
    reference: reference || null,
    notes: notes || null,
    costs: toCosts(costs).map((c, i) => {
      const only = costs[i]?.itemCode ?? "";
      return { ...c, itemCode: items.has(only) ? only : null };
    }),
  };
  const complete = chosen.length > 0 && costsComplete(costs);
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
                        !chosen.includes(r) &&
                        (!chosen[0] ||
                          (r.warehouseCode === chosen[0].warehouseCode &&
                            r.shipmentId === chosen[0].shipmentId)),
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
            <CostLines
              value={costs}
              items={items}
              onChange={(next) => {
                setCosts(next);
                setUnsaved(true);
              }}
            />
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
