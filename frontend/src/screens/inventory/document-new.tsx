"use client";

import { useQuery } from "@tanstack/react-query";
import { useState } from "react";
import { useDocumentForm } from "@/components/documents/correct";
import { StockAccountSelect, useBalances, WarehouseSelect } from "@/components/inventory/pickers";
import { ProblemMessage } from "@/components/problem-message";
import { QueryState } from "@/components/query-state";
import { Button, Card, CardBody, CardFooter, Field, Input, Select } from "@/components/ui";
import { useSubmit } from "@/components/use-submit";
import { useScreenTab } from "@/components/workspace/workspace";
import { type StockDocument, type StockKind, stockApi } from "@/lib/api/inventory/stock";
import { batchLines } from "@/lib/batches";
import { parseAmount, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { paths, refresh } from "./shared";
import { batchesOf, emptyLine, needsCost, nextKey, StockLines } from "./stock-lines";

export const ReceiveStock = () => <NewStockDocument kind="Receipt" />;
export const IssueStock = () => <NewStockDocument kind="Issue" />;
export const MoveStock = () => <NewStockDocument kind="Transfer" />;
export const CountStock = () => <NewStockDocument kind="Count" />;

export function CorrectStockScreen() {
  const id = useScreenTab().params.id ?? "";
  const document = useQuery({ queryKey: ["inv", "document", id], queryFn: () => stockApi.document(id) });
  return (
    <QueryState query={document}>
      {({ kind, ...d }) =>
        kind !== "CostChange" &&
        kind !== "Arrival" && <NewStockDocument kind={kind} correcting={{ ...d, kind }} />
      }
    </QueryState>
  );
}

const blank = () => ({
  date: today(),
  warehouseCode: "",
  toWarehouseCode: "",
  accountCode: "",
  reference: "",
  notes: "",
  travels: false,
});

const draftOf = (d: StockDocument): ReturnType<typeof blank> => ({
  date: d.date,
  warehouseCode: d.warehouseCode,
  toWarehouseCode: d.toWarehouseCode ?? "",
  accountCode: d.contraAccountCode ?? "",
  reference: d.reference ?? "",
  notes: d.notes ?? "",
  travels: d.travels,
});
const linesOf = (d: StockDocument) =>
  d.lines.map((l, i) => ({
    key: i + 1,
    itemCode: l.itemCode,
    quantity: String(l.quantity),
    unitCost: l.unitCost === null ? "" : String(l.unitCost),
    batches: batchLines(l.batches),
  }));

function NewStockDocument({ kind, correcting }: { kind: StockKind; correcting?: StockDocument }) {
  const [document, setDocument] = useState(() => (correcting ? draftOf(correcting) : blank()));
  const [lines, setLines] = useState(() => (correcting ? linesOf(correcting) : [emptyLine()]));
  const { busy, problem, run } = useSubmit();
  const form = useDocumentForm(correcting);
  const { setUnsaved } = useScreenTab();
  const { warehouseCode, toWarehouseCode, accountCode } = document;
  const { data: balances } = useBalances({ warehouseCode }, warehouseCode !== "");
  const onHand = balances ? new Map(balances.map((b) => [b.itemCode, b.quantity])) : null;
  const set = (patch: Partial<typeof document>) => setDocument((d) => ({ ...d, ...patch }));
  const changeLines = (next: typeof lines) => {
    setLines(next);
    setUnsaved(true);
  };

  /** Everything the system says is there, still to be counted. */
  const listAll = () => {
    const kept = lines.filter((l) => l.itemCode);
    const first = nextKey(kept);
    const missing = (balances ?? []).filter((b) => !kept.some((l) => l.itemCode === b.itemCode));
    changeLines([...kept, ...missing.map((b, i) => ({ ...emptyLine(first + i), itemCode: b.itemCode }))]);
  };

  const save = run(async () => {
    const request = {
      kind,
      date: document.date,
      warehouseCode,
      toWarehouseCode: kind === "Transfer" ? toWarehouseCode : null,
      contraAccountCode: kind === "Receipt" || kind === "Issue" ? accountCode : null,
      reference: document.reference || null,
      notes: document.notes || null,
      travels: kind === "Transfer" && document.travels,
      lines: lines.map((l) => ({
        itemCode: l.itemCode,
        quantity: parseAmount(l.quantity),
        unitCost: needsCost(kind, l, onHand?.get(l.itemCode) ?? 0) ? parseAmount(l.unitCost) : null,
        batches: batchesOf(kind, l),
      })),
    };
    const saved = await (correcting
      ? stockApi.correctDocument(correcting.id, request)
      : stockApi.createDocument(request));
    setDocument(blank());
    setLines([emptyLine()]);
    form.done(saved, {
      path: `${paths.documents}/${saved.id}`,
      queryKey: ["inv", "document", saved.id],
      refresh,
      said: saved.postedAt && msg("doc.saved", { number: saved.number }),
    });
  });

  return (
    <>
      {form.header(msg(`stock.new.${kind}`), msg(`stock.new.${kind}.intro`))}
      <Card>
        <form onSubmit={save}>
          <CardBody className="space-y-6">
            <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
              <Field label={msg(kind === "Transfer" ? "stock.from" : "stock.warehouse")} required>
                <WarehouseSelect
                  value={warehouseCode}
                  except={[toWarehouseCode]}
                  onChange={(next) => {
                    set({ warehouseCode: next });
                    // Batches chosen from the other warehouse are not here.
                    if (kind !== "Receipt") setLines(lines.map((l) => ({ ...l, batches: [] })));
                  }}
                />
              </Field>
              {kind === "Transfer" && (
                <Field label={msg("stock.to")} required>
                  <WarehouseSelect
                    value={toWarehouseCode}
                    except={[warehouseCode]}
                    onChange={(next) => set({ toWarehouseCode: next })}
                  />
                </Field>
              )}
              {kind === "Transfer" && (
                <Field
                  label={msg("way.when")}
                  hint={msg(document.travels ? "way.when.laterHint" : "way.when.nowHint")}
                >
                  <Select
                    value={document.travels ? "later" : "now"}
                    onChange={(e) => set({ travels: e.target.value === "later" })}
                  >
                    <option value="now">{msg("way.when.now")}</option>
                    <option value="later">{msg("way.when.later")}</option>
                  </Select>
                </Field>
              )}
              {(kind === "Receipt" || kind === "Issue") && (
                <Field
                  label={msg(kind === "Issue" ? "stock.chargedTo" : "stock.cameFrom")}
                  required
                  hint={msg(kind === "Issue" ? "stock.chargedToHint" : "stock.cameFromHint")}
                >
                  <StockAccountSelect
                    type={kind === "Issue" ? ["Expense", "Asset"] : ["Liability", "Equity", "Asset"]}
                    value={accountCode}
                    onChange={(next) => set({ accountCode: next })}
                  />
                </Field>
              )}
              <Field label={msg("ledger.journal.date")} required>
                <Input type="date" value={document.date} onChange={(e) => set({ date: e.target.value })} />
              </Field>
              <Field label={msg("ledger.journal.reference")}>
                <Input
                  value={document.reference}
                  maxLength={50}
                  onChange={(e) => set({ reference: e.target.value })}
                />
              </Field>
              <Field
                label={msg("doc.notes")}
                className={kind === "Count" ? "lg:col-span-3" : "lg:col-span-2"}
              >
                <Input
                  value={document.notes}
                  maxLength={500}
                  onChange={(e) => set({ notes: e.target.value })}
                />
              </Field>
            </div>
            {kind === "Count" && (
              <Button variant="secondary" size="sm" onClick={listAll} disabled={!balances?.length}>
                {msg("stock.listAll")}
              </Button>
            )}
            <StockLines
              kind={kind}
              lines={lines}
              onChange={changeLines}
              onHand={onHand}
              warehouseCode={warehouseCode}
            />
            <ProblemMessage problem={problem} />
          </CardBody>
          <CardFooter>
            <Button type="submit" loading={busy}>
              {form.submitLabel(msg(`stock.save.${kind}`))}
            </Button>
          </CardFooter>
        </form>
      </Card>
    </>
  );
}
