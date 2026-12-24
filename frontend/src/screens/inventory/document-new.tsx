"use client";

import { useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { StockAccountSelect, useBalances, WarehouseSelect } from "@/components/inventory/pickers";
import { ProblemMessage } from "@/components/problem-message";
import { Button, Card, CardBody, CardFooter, Field, Input, PageHeader, toast } from "@/components/ui";
import { useSubmit } from "@/components/use-submit";
import { useScreenTab, useWorkspace } from "@/components/workspace/workspace";
import { type StockKind, stockApi } from "@/lib/api/inventory/stock";
import { parseAmount, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { paths, refresh } from "./shared";
import { emptyLine, needsCost, nextKey, StockLines } from "./stock-lines";

export const ReceiveStock = () => <NewStockDocument kind="Receipt" />;
export const IssueStock = () => <NewStockDocument kind="Issue" />;
export const MoveStock = () => <NewStockDocument kind="Transfer" />;
export const CountStock = () => <NewStockDocument kind="Count" />;

const blank = () => ({
  date: today(),
  warehouseCode: "",
  toWarehouseCode: "",
  accountCode: "",
  reference: "",
  notes: "",
});

function NewStockDocument({ kind }: { kind: StockKind }) {
  const [document, setDocument] = useState(blank);
  const [lines, setLines] = useState(() => [emptyLine()]);
  const { busy, problem, run } = useSubmit();
  const { setUnsaved } = useScreenTab();
  const { open } = useWorkspace();
  const queries = useQueryClient();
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
    const saved = await stockApi.createDocument({
      kind,
      date: document.date,
      warehouseCode,
      toWarehouseCode: kind === "Transfer" ? toWarehouseCode : null,
      contraAccountCode: kind === "Receipt" || kind === "Issue" ? accountCode : null,
      reference: document.reference || null,
      notes: document.notes || null,
      lines: lines.map((l) => ({
        itemCode: l.itemCode,
        quantity: parseAmount(l.quantity),
        unitCost: needsCost(kind, l, onHand?.get(l.itemCode) ?? 0) ? parseAmount(l.unitCost) : null,
      })),
    });
    if (saved.status === "Pending") toast.success(msg("doc.sentForApproval", { number: saved.number }));
    else if (saved.postedAt) toast.success(msg("doc.saved", { number: saved.number }));
    setDocument(blank());
    setLines([emptyLine()]);
    setUnsaved(false);
    for (const queryKey of refresh) queries.invalidateQueries({ queryKey });
    queries.setQueryData(["inv", "document", saved.id], saved); // its tab shows it at once
    open(`${paths.documents}/${saved.id}`);
  });

  return (
    <>
      <PageHeader title={msg(`stock.new.${kind}`)} description={msg(`stock.new.${kind}.intro`)} />
      <Card>
        <form onSubmit={save}>
          <CardBody className="space-y-6">
            <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
              <Field label={msg(kind === "Transfer" ? "stock.from" : "stock.warehouse")} required>
                <WarehouseSelect
                  value={warehouseCode}
                  except={[toWarehouseCode]}
                  onChange={(next) => set({ warehouseCode: next })}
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
            <StockLines kind={kind} lines={lines} onChange={changeLines} onHand={onHand} />
            <ProblemMessage problem={problem} />
          </CardBody>
          <CardFooter>
            <Button type="submit" loading={busy}>
              {msg(`stock.save.${kind}`)}
            </Button>
          </CardFooter>
        </form>
      </Card>
    </>
  );
}
