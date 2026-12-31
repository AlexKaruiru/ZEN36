"use client";

import { useQuery, useQueryClient } from "@tanstack/react-query";
import { useEffect } from "react";
import { ApprovalActions, approvalFacts } from "@/components/approval-actions";
import { PreviewButton } from "@/components/documents/preview";
import { PostAgain, PostingAlert, PostingBadge } from "@/components/posting";
import { QueryState } from "@/components/query-state";
import { Button, Card, CardBody, type Column, DataTable, Facts, PageHeader, TextLink } from "@/components/ui";
import { ScreenLink, useCan, useScreenTab, useWorkspace } from "@/components/workspace/workspace";
import { type GoodsReceipt, purchasingApi } from "@/lib/api/procurement/purchasing";
import { batchText } from "@/lib/batches";
import { formatDate, formatMoney, formatNumber } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { receiptPaper } from "./papers";
import { OrderLink, paths } from "./shared";

const refresh = [["proc"], ["inv"], ["ledger"]];

const batches: Column<GoodsReceipt["lines"][number]> = {
  id: "batches",
  accessorFn: (l) => l.batches.map(batchText).join("; "),
  header: msg("batch.many"),
};
const columns: Column<GoodsReceipt["lines"][number]>[] = [
  { accessorKey: "description", header: msg("doc.line"), meta: { primary: true } },
  { accessorKey: "itemCode", header: msg("stock.item") },
  {
    accessorKey: "quantity",
    header: msg("po.received"),
    meta: { numeric: true },
    cell: ({ row }) => formatNumber(row.original.quantity),
  },
  {
    accessorKey: "unitPrice",
    header: msg("doc.unitPrice"),
    meta: { numeric: true },
    cell: ({ row }) => formatMoney(row.original.unitPrice),
  },
];

const unitCost: Column<GoodsReceipt["lines"][number]> = {
  accessorKey: "unitCost",
  header: msg("grn.unitCost"),
  meta: { numeric: true },
  cell: ({ row }) => (row.original.unitCost === null ? null : formatMoney(row.original.unitCost)),
};

export default function ReceiptScreen() {
  const id = useScreenTab().params.id ?? "";
  const receipt = useQuery({ queryKey: ["proc", "receipt", id], queryFn: () => purchasingApi.receipt(id) });
  return <QueryState query={receipt}>{(r) => <ReceiptPage receipt={r} />}</QueryState>;
}

function ReceiptPage({ receipt }: { receipt: GoodsReceipt }) {
  const { setTitle } = useScreenTab();
  useEffect(() => setTitle(receipt.number), [setTitle, receipt.number]);
  const queries = useQueryClient();
  const { open } = useWorkspace();
  const canReturn = useCan("proc.receipts.edit");
  const asPaper = async () => {
    const order = await queries.ensureQueryData({
      queryKey: ["proc", "order", receipt.orderId],
      queryFn: () => purchasingApi.order(receipt.orderId),
    });
    return receiptPaper(receipt, order.supplierName);
  };
  return (
    <>
      <PageHeader
        title={
          <span className="flex items-center gap-3">
            {receipt.number}
            <PostingBadge record={receipt} done={msg("grn.received")} />
          </span>
        }
        description={receipt.notes}
        actions={
          <>
            <PreviewButton of={asPaper} />
            {canReturn && receipt.postedAt && (
              <Button variant="secondary" onClick={() => open(`${paths.receipts}/${receipt.id}/return`)}>
                {msg("prt.fromReceipt")}
              </Button>
            )}
            {canReturn && receipt.postedAt && receipt.lines.some((l) => l.itemCode) && (
              <Button variant="secondary" onClick={() => open(`${paths.receipts}/${receipt.id}/costs`)}>
                {msg("landed.fromReceipt")}
              </Button>
            )}
            <ApprovalActions
              name={receipt.number}
              record={receipt}
              permission="proc.receipts.approve"
              effect={msg("grn.approveEffect")}
              approve={(remarks) => purchasingApi.decideReceipt(receipt.id, "approve", remarks)}
              reject={(remarks) => purchasingApi.decideReceipt(receipt.id, "reject", remarks)}
              refresh={refresh}
            />
            <PostAgain
              record={receipt}
              permission="proc.receipts.approve"
              post={() => purchasingApi.postReceipt(receipt.id)}
              refresh={refresh}
            />
          </>
        }
      />
      <div className="space-y-6">
        <PostingAlert record={receipt} />
        <Card>
          <CardBody>
            <Facts
              items={[
                {
                  label: msg("po.one"),
                  value: <OrderLink id={receipt.orderId} number={receipt.orderNumber} />,
                },
                { label: msg("grn.date"), value: formatDate(receipt.date) },
                { label: msg("stock.warehouse"), value: receipt.warehouseCode },
                {
                  label: msg("ship.one"),
                  value: receipt.shipmentId && (
                    <TextLink asChild>
                      <ScreenLink href={`${paths.shipments}/${receipt.shipmentId}`}>
                        {receipt.shipmentNumber}
                      </ScreenLink>
                    </TextLink>
                  ),
                },
                { label: msg("grn.stockDocument"), value: receipt.stockDocumentNumber },
                {
                  label: msg("doc.rate"),
                  value:
                    receipt.exchangeRate &&
                    receipt.rateDate &&
                    msg("doc.rateOf", {
                      rate: formatNumber(receipt.exchangeRate),
                      date: formatDate(receipt.rateDate),
                    }),
                },
                ...approvalFacts(receipt),
              ]}
            />
          </CardBody>
        </Card>
        <DataTable
          label={msg("order.lines")}
          columns={[
            ...columns,
            ...(receipt.exchangeRate && receipt.postedAt ? [unitCost] : []),
            ...(receipt.lines.some((l) => l.batches.length > 0) ? [batches] : []),
          ]}
          rows={receipt.lines}
          rowId={(l) => String(l.orderLineNo)}
          searchable={false}
          pageSize={100}
        />
      </div>
    </>
  );
}
