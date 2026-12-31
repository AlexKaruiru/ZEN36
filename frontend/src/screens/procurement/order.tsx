"use client";

import { useQuery, useQueryClient } from "@tanstack/react-query";
import { useEffect } from "react";
import { ApprovalActions, approvalFacts } from "@/components/approval-actions";
import { CorrectButton } from "@/components/documents/correct";
import { EmailButton } from "@/components/documents/email";
import { PreviewButton } from "@/components/documents/preview";
import { partyEmail, payables } from "@/components/ledger/trade";
import { EndOrder } from "@/components/orders/end-order";
import { QueryState } from "@/components/query-state";
import { Button, Card, CardBody, type Column, DataTable, Facts, PageHeader, Section } from "@/components/ui";
import { useCan, useScreenTab, useWorkspace } from "@/components/workspace/workspace";
import { type PurchaseOrder, purchasingApi } from "@/lib/api/procurement/purchasing";
import { markOf } from "@/lib/documents/approval";
import { formatDate, formatMoney, formatNumber } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { orderPaper } from "./papers";
import { SupplierName } from "./pickers";
import {
  canInvoice,
  canReceive,
  invoiceColumns,
  isOpen,
  OrderBadge,
  paths,
  receiptColumns,
  returnColumns,
} from "./shared";

type Line = PurchaseOrder["lines"][number];

const quantity = (key: "quantity" | "received" | "invoiced" | "returned", header: string): Column<Line> => ({
  accessorKey: key,
  header,
  meta: { numeric: true },
  cell: ({ row }) => formatNumber(row.original[key]),
});

/** Most orders have nothing sent back before it was invoiced: the column shows only when there is. */
const columnsOf = (order: PurchaseOrder): Column<Line>[] => [
  { accessorKey: "description", header: msg("doc.line"), meta: { primary: true } },
  {
    id: "target",
    accessorFn: (l) => l.itemCode ?? l.expenseAccountCode,
    header: msg("stock.itemOrAccount"),
  },
  quantity("quantity", msg("doc.ordered")),
  quantity("received", msg("po.received")),
  quantity("invoiced", msg("order.invoiced")),
  ...(order.lines.some((l) => l.returned > 0) ? [quantity("returned", msg("return.uninvoiced"))] : []),
  {
    accessorKey: "unitPrice",
    header: msg("doc.unitPrice"),
    meta: { numeric: true },
    cell: ({ row }) => formatMoney(row.original.unitPrice),
  },
  { accessorKey: "taxCode", header: msg("doc.taxCode") },
  {
    accessorKey: "net",
    header: msg("doc.net"),
    meta: { numeric: true },
    cell: ({ row }) => formatMoney(row.original.net),
  },
];

export default function OrderScreen() {
  const id = useScreenTab().params.id ?? "";
  const order = useQuery({ queryKey: ["proc", "order", id], queryFn: () => purchasingApi.order(id) });
  return <QueryState query={order}>{(o) => <OrderPage order={o} />}</QueryState>;
}

function OrderPage({ order }: { order: PurchaseOrder }) {
  const { setTitle } = useScreenTab();
  useEffect(() => setTitle(order.number), [setTitle, order.number]);
  const { open } = useWorkspace();
  const queries = useQueryClient();
  const { data: receipts = [] } = useQuery({
    queryKey: ["proc", "receipts", { orderId: order.id }],
    queryFn: () => purchasingApi.receipts(order.id),
  });
  const { data: invoices = [] } = useQuery({
    queryKey: ["proc", "invoices", { orderId: order.id }],
    queryFn: () => purchasingApi.invoices(order.id),
  });
  const { data: returns = [] } = useQuery({
    queryKey: ["proc", "returns", { orderId: order.id }],
    queryFn: () => purchasingApi.returns(order.id),
  });
  const mayEdit = useCan("proc.orders.edit");
  const mayReceive = useCan("proc.receipts.edit");
  const mayInvoice = useCan("proc.invoices.match");

  return (
    <>
      <PageHeader
        title={
          <span className="flex items-center gap-3">
            {order.number}
            <OrderBadge order={order} />
          </span>
        }
        description={order.supplierName}
        actions={
          <>
            <PreviewButton of={() => orderPaper(order)} />
            <EmailButton
              of={() => orderPaper(order)}
              to={() => partyEmail(queries, payables, order.supplierCode)}
              name={order.supplierName}
              mark={markOf(order)}
            />
            <CorrectButton
              record={order}
              permission="proc.orders.edit"
              path={`${paths.orders}/${order.id}`}
            />
            <ApprovalActions
              name={order.number}
              record={order}
              permission="proc.orders.approve"
              effect={msg("po.approveEffect")}
              approve={(remarks) => purchasingApi.decideOrder(order, "approve", remarks)}
              reject={(remarks) => purchasingApi.decideOrder(order, "reject", remarks)}
              refresh={[["proc"]]}
            />
            {mayEdit && isOpen(order) && (
              <EndOrder
                number={order.number}
                started={order.lines.some((l) => l.received > 0)}
                body={{ close: msg("po.closeBody"), cancel: msg("po.cancelBody") }}
                end={(how) => purchasingApi.endOrder(order.id, how)}
                refresh={[["proc"]]}
              />
            )}
            {mayEdit && canReceive(order) && (
              <Button variant="secondary" onClick={() => open(`${paths.orders}/${order.id}/ship`)}>
                {msg("ship.new")}
              </Button>
            )}
            {mayInvoice && canInvoice(order) && (
              <Button variant="secondary" onClick={() => open(`${paths.orders}/${order.id}/invoice`)}>
                {msg("pi.new")}
              </Button>
            )}
            {mayReceive && canReceive(order) && (
              <Button onClick={() => open(`${paths.orders}/${order.id}/receive`)}>{msg("grn.new")}</Button>
            )}
          </>
        }
      />
      <div className="space-y-6">
        <Card>
          <CardBody>
            <Facts
              items={[
                {
                  label: msg("ap.party"),
                  value: <SupplierName code={order.supplierCode} name={order.supplierName} />,
                },
                { label: msg("order.date"), value: formatDate(order.orderDate) },
                { label: msg("po.expected"), value: order.expectedDate && formatDate(order.expectedDate) },
                { label: msg("po.receiveInto"), value: order.warehouseCode },
                { label: msg("ledger.journal.reference"), value: order.reference },
                {
                  label: msg("order.beforeTax"),
                  value: `${formatMoney(order.netTotal)} ${order.currencyCode}`,
                },
                ...approvalFacts(order),
                { label: msg("doc.notes"), value: order.notes, wide: true },
              ]}
            />
          </CardBody>
        </Card>
        <DataTable
          label={msg("order.lines")}
          columns={columnsOf(order)}
          rows={order.lines}
          rowId={(l) => String(l.lineNo)}
          searchable={false}
          pageSize={100}
        />
        {receipts.length > 0 && (
          <Section title={msg("menu.proc.goods_receipts")}>
            <DataTable
              label={msg("menu.proc.goods_receipts")}
              columns={receiptColumns(true)}
              rows={receipts}
              rowId={(r) => r.id}
              onRowClick={(r) => open(`${paths.receipts}/${r.id}`)}
              searchable={false}
            />
          </Section>
        )}
        {invoices.length > 0 && (
          <Section title={msg("menu.proc.supplier_invoices")}>
            <DataTable
              label={msg("menu.proc.supplier_invoices")}
              columns={invoiceColumns()}
              rows={invoices}
              rowId={(i) => i.id}
              onRowClick={(i) => open(`${paths.invoices}/${i.id}`)}
              searchable={false}
            />
          </Section>
        )}
        {returns.length > 0 && (
          <Section title={msg("menu.proc.returns")}>
            <DataTable
              label={msg("menu.proc.returns")}
              columns={returnColumns(true)}
              rows={returns}
              rowId={(r) => r.id}
              onRowClick={(r) => open(`${paths.returns}/${r.id}`)}
              searchable={false}
            />
          </Section>
        )}
      </div>
    </>
  );
}
