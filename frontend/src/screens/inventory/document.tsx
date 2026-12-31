"use client";

import { useQuery } from "@tanstack/react-query";
import { useEffect } from "react";
import { ApprovalActions, approvalFacts } from "@/components/approval-actions";
import { CorrectButton } from "@/components/documents/correct";
import { PreviewButton } from "@/components/documents/preview";
import { useItems, useStockAccounts, useWarehouseNames } from "@/components/inventory/pickers";
import { JournalLink } from "@/components/ledger/links";
import { PostAgain, PostingAlert, PostingBadge } from "@/components/posting";
import { QueryState } from "@/components/query-state";
import { Button, Card, CardBody, type Column, DataTable, Facts, PageHeader } from "@/components/ui";
import { useCan, useScreenTab, useWorkspace } from "@/components/workspace/workspace";
import { type StockDocument, stockApi } from "@/lib/api/inventory/stock";
import { batchText } from "@/lib/batches";
import { approvalLines, markOf } from "@/lib/documents/approval";
import type { Doc } from "@/lib/documents/document";
import { tableOf } from "@/lib/documents/from-columns";
import { formatDate, formatMoney, formatNumber } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { documentValue, kinds, lineValue, paths, refresh } from "./shared";

type Line = StockDocument["lines"][number];

export default function StockDocumentScreen() {
  const id = useScreenTab().params.id ?? "";
  const document = useQuery({ queryKey: ["inv", "document", id], queryFn: () => stockApi.document(id) });
  return <QueryState query={document}>{(d) => <DocumentPage document={d} />}</QueryState>;
}

function DocumentPage({ document }: { document: StockDocument }) {
  const { kind } = document;
  const { setTitle } = useScreenTab();
  useEffect(() => setTitle(document.number), [setTitle, document.number]);
  const { data: items = [] } = useItems();
  const { data: accounts = [] } = useStockAccounts();
  const names = useWarehouseNames();
  const { open } = useWorkspace();
  const seesLedger = useCan("fin.accounts.view");
  const byCode = new Map(items.map((i) => [i.code, i]));
  const contra = document.contraAccountCode;

  const isCount = kind === "Count";
  const value = documentValue(document);
  const amount = (id: string, header: string, of: (l: Line) => number | null): Column<Line> => ({
    id,
    accessorFn: of,
    header,
    meta: { numeric: true },
    cell: ({ getValue }) => getValue() !== null && formatMoney(getValue() as number),
  });
  const columns: Column<Line>[] = [
    {
      id: "item",
      accessorFn: (l) => byCode.get(l.itemCode)?.name ?? l.itemCode,
      header: msg("doc.line"),
      meta: { primary: true },
    },
    { accessorKey: "itemCode", header: msg("ledger.col.code") },
    {
      accessorKey: "quantity",
      header: msg(isCount ? "stock.counted" : kind === "Arrival" ? "way.arrived" : "doc.quantity"),
      meta: { numeric: true },
      cell: ({ row: { original: l } }) =>
        `${formatNumber(l.quantity)} ${byCode.get(l.itemCode)?.unit ?? ""}`.trim(),
    },
  ];
  if (document.lines.some((l) => l.batches.length > 0)) {
    columns.push({
      id: "batches",
      accessorFn: (l) => l.batches.map(batchText).join("; "),
      header: msg("batch.many"),
    });
  }
  if (document.lines.some((l) => l.missing > 0)) {
    columns.push({
      accessorKey: "missing",
      header: msg("way.missing"),
      meta: { numeric: true },
      cell: ({ row: { original: l } }) => formatNumber(l.missing),
    });
  }
  if (isCount) {
    columns.push({
      accessorKey: "quantityChange",
      header: msg("stock.difference"),
      meta: { numeric: true },
      cell: ({ row: { original: l } }) =>
        l.quantityChange !== null && `${l.quantityChange > 0 ? "+" : ""}${formatNumber(l.quantityChange)}`,
    });
  }
  if (document.lines.some((l) => l.unitCost !== null))
    columns.push(amount("unitCost", msg("stock.unitCost"), (l) => l.unitCost));
  if (kind === "CostChange") columns.push(amount("addedCost", msg("stock.costs"), (l) => l.addedCost));
  if (document.postedAt)
    columns.push(amount("value", msg("stock.value"), isCount ? lineValue : (l) => l.value));

  const effect = document.travels ? "way.approve" : (`stock.approve.${kind}` as const);
  const travelled = document.travels && document.postedAt ? document.id : document.transferId;
  const warehouse = (code: string | null) => code && (names.get(code) ?? code);
  const asPaper = (): Doc => ({
    title: msg(`stock.kind.${kind}`),
    number: document.number,
    mark: markOf(document),
    facts: [
      {
        label: msg(kind === "Transfer" ? "stock.from" : "stock.warehouse"),
        value: warehouse(document.warehouseCode),
      },
      { label: msg("stock.to"), value: warehouse(document.toWarehouseCode) },
      { label: msg("way.when"), value: document.travels && msg("way.when.later") },
      { label: msg("ledger.journal.date"), value: document.date },
      { label: msg("ledger.journal.reference"), value: document.reference },
      ...approvalLines(document),
    ],
    tables: [tableOf(columns, document.lines)],
    sums:
      value !== null
        ? [{ label: msg(isCount ? "stock.valueChange" : "stock.value"), value, strong: true }]
        : [],
    notes: [document.notes],
    sign: [msg("file.deliveredBy"), msg("file.receivedBy")],
  });

  return (
    <>
      <PageHeader
        title={
          <span className="flex items-center gap-3">
            {document.number}
            <PostingBadge record={document} />
          </span>
        }
        description={msg(`stock.kind.${kind}`)}
        actions={
          <>
            <PreviewButton of={asPaper} />
            {travelled && (
              <Button variant="secondary" onClick={() => open(`${paths.onTheWay}/${travelled}`)}>
                {msg("way.show")}
              </Button>
            )}
            {kind !== "CostChange" && kind !== "Arrival" && (
              <CorrectButton
                record={document}
                permission={kinds[kind].permission}
                path={`${paths.documents}/${document.id}`}
              />
            )}
            <ApprovalActions
              name={document.number}
              record={document}
              permission="inv.documents.approve"
              effect={msg(effect)}
              approve={(remarks) => stockApi.decideDocument(document, "approve", remarks)}
              reject={(remarks) => stockApi.decideDocument(document, "reject", remarks)}
              refresh={refresh}
            />
            <PostAgain
              record={document}
              permission="inv.documents.approve"
              post={() => stockApi.postDocument(document.id)}
              refresh={refresh}
            />
          </>
        }
      />
      <div className="space-y-6">
        <PostingAlert record={document} />
        <Card>
          <CardBody>
            <Facts
              items={[
                {
                  label: msg(kind === "Transfer" ? "stock.from" : "stock.warehouse"),
                  value: names.get(document.warehouseCode) ?? document.warehouseCode,
                },
                {
                  label: msg("stock.to"),
                  value:
                    document.toWarehouseCode &&
                    (names.get(document.toWarehouseCode) ?? document.toWarehouseCode),
                },
                { label: msg("way.when"), value: document.travels && msg("way.when.later") },
                { label: msg("ledger.journal.date"), value: formatDate(document.date) },
                {
                  label: msg(
                    kind === "Issue"
                      ? "stock.chargedTo"
                      : kind === "CostChange"
                        ? "stock.costsOwed"
                        : "stock.cameFrom",
                  ),
                  value: contra && `${contra} ${accounts.find((a) => a.code === contra)?.name ?? ""}`,
                },
                { label: msg("ledger.journal.reference"), value: document.reference },
                { label: msg("batch.party"), value: document.party },
                {
                  label: msg(isCount ? "stock.valueChange" : "stock.value"),
                  value: value !== null && formatMoney(value),
                },
                {
                  label: msg("ledger.journal.one"),
                  value: seesLedger && document.journalId && <JournalLink id={document.journalId} />,
                },
                ...approvalFacts(document),
                { label: msg("doc.notes"), value: document.notes, wide: true },
              ]}
            />
          </CardBody>
        </Card>
        <DataTable
          label={msg("stock.lines")}
          columns={columns}
          rows={document.lines}
          rowId={(l) => l.itemId}
          searchable={document.lines.length > 25}
          pageSize={100}
        />
      </div>
    </>
  );
}
