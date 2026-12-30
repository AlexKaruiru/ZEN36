"use client";

import { useQuery, useQueryClient } from "@tanstack/react-query";
import { useEffect } from "react";
import { ApprovalActions, approvalFacts } from "@/components/approval-actions";
import { CorrectButton } from "@/components/documents/correct";
import { EmailButton } from "@/components/documents/email";
import { PreviewButton } from "@/components/documents/preview";
import { partyEmail, receivables } from "@/components/ledger/trade";
import { EndOrder } from "@/components/orders/end-order";
import { QueryState } from "@/components/query-state";
import { Button, Card, CardBody, type Column, DataTable, Facts, PageHeader, Section } from "@/components/ui";
import { useCan, useScreenTab, useWorkspace } from "@/components/workspace/workspace";
import { type SalesOrder, sellingApi } from "@/lib/api/sales/selling";
import { markOf } from "@/lib/documents/approval";
import { formatDate, formatMoney, formatNumber } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { allowCredit, OrderChecksCard, useOrderChecks } from "./order-checks";
import { orderPaper } from "./papers";
import { CustomerName } from "./pickers";
import {
  canDeliver,
  canInvoice,
  deliveryColumns,
  invoiceColumns,
  isOpen,
  OrderBadge,
  paths,
  priceColumn,
  QuoteLink,
  returnColumns,
} from "./shared";

type Line = SalesOrder["lines"][number];

const quantity = (key: "quantity" | "delivered" | "invoiced" | "returned", header: string): Column<Line> => ({
  accessorKey: key,
  header,
  meta: { numeric: true },
  cell: ({ row }) => formatNumber(row.original[key]),
});

/** Most orders have nothing back before it was invoiced: the column shows only when there is. */
const columnsOf = (order: SalesOrder): Column<Line>[] => [
  { accessorKey: "description", header: msg("doc.line"), meta: { primary: true } },
  {
    id: "target",
    accessorFn: (l) => l.itemCode ?? l.incomeAccountCode,
    header: msg("stock.itemOrAccount"),
  },
  quantity("quantity", msg("doc.ordered")),
  quantity("delivered", msg("so.delivered")),
  quantity("invoiced", msg("order.invoiced")),
  ...(order.lines.some((l) => l.returned > 0) ? [quantity("returned", msg("return.uninvoiced"))] : []),
  priceColumn<Line>(),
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
  const order = useQuery({ queryKey: ["sales", "order", id], queryFn: () => sellingApi.order(id) });
  return <QueryState query={order}>{(o) => <OrderPage order={o} />}</QueryState>;
}

function OrderPage({ order }: { order: SalesOrder }) {
  const { setTitle } = useScreenTab();
  useEffect(() => setTitle(order.number), [setTitle, order.number]);
  const { open } = useWorkspace();
  const queries = useQueryClient();
  const { data: deliveries = [] } = useQuery({
    queryKey: ["sales", "deliveries", { orderId: order.id }],
    queryFn: () => sellingApi.deliveries(order.id),
  });
  const { data: invoices = [] } = useQuery({
    queryKey: ["sales", "invoices", { orderId: order.id }],
    queryFn: () => sellingApi.invoices(order.id),
  });
  const { data: returns = [] } = useQuery({
    queryKey: ["sales", "returns", { orderId: order.id }],
    queryFn: () => sellingApi.returns(order.id),
  });
  const mayEdit = useCan("sales.orders.edit");
  const mayDeliver = useCan("sales.deliveries.edit");
  const mayInvoice = useCan("sales.invoices.create");
  const checks = useOrderChecks(order);
  const overCredit = useCan(allowCredit) && !!checks?.credit?.reason;

  return (
    <>
      <PageHeader
        title={
          <span className="flex items-center gap-3">
            {order.number}
            <OrderBadge order={order} />
          </span>
        }
        description={order.customerName}
        actions={
          <>
            <PreviewButton of={() => orderPaper(order)} />
            <EmailButton
              of={() => orderPaper(order)}
              to={() => partyEmail(queries, receivables, order.customerCode)}
              name={order.customerName}
              mark={markOf(order)}
            />
            <CorrectButton
              record={order}
              permission="sales.orders.edit"
              path={`${paths.orders}/${order.id}`}
            />
            <ApprovalActions
              name={order.number}
              record={order}
              permission="sales.orders.approve"
              effect={msg(overCredit ? "so.credit.approveEffect" : "so.approveEffect")}
              reasonToApprove={overCredit}
              approve={(remarks) => sellingApi.approveOrder(order, remarks, overCredit)}
              reject={(remarks) => sellingApi.rejectOrder(order, remarks)}
              refresh={[["sales"]]}
            />
            {mayEdit && isOpen(order) && (
              <EndOrder
                number={order.number}
                started={order.lines.some((l) => l.delivered > 0)}
                body={{ close: msg("so.closeBody"), cancel: msg("so.cancelBody") }}
                end={(how) => sellingApi.endOrder(order.id, how)}
                refresh={[["sales"]]}
              />
            )}
            {mayInvoice && canInvoice(order) && (
              <Button variant="secondary" onClick={() => open(`${paths.orders}/${order.id}/invoice`)}>
                {msg("si.new")}
              </Button>
            )}
            {mayDeliver && canDeliver(order) && (
              <Button onClick={() => open(`${paths.orders}/${order.id}/deliver`)}>{msg("dn.new")}</Button>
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
                  label: msg("ar.party"),
                  value: <CustomerName code={order.customerCode} name={order.customerName} />,
                },
                { label: msg("order.date"), value: formatDate(order.orderDate) },
                { label: msg("so.expected"), value: order.expectedDate && formatDate(order.expectedDate) },
                { label: msg("so.deliverFrom"), value: order.warehouseCode },
                { label: msg("ledger.journal.reference"), value: order.reference },
                {
                  label: msg("quote.one"),
                  value: order.quoteId && order.quoteNumber && (
                    <QuoteLink id={order.quoteId} number={order.quoteNumber} />
                  ),
                },
                {
                  label: msg("order.beforeTax"),
                  value: `${formatMoney(order.netTotal)} ${order.currencyCode}`,
                },
                ...approvalFacts(order),
                { label: msg("so.credit.exception"), value: order.creditException, wide: true },
                { label: msg("doc.notes"), value: order.notes, wide: true },
              ]}
            />
          </CardBody>
        </Card>
        <OrderChecksCard order={order} checks={checks} />
        <DataTable
          label={msg("order.lines")}
          columns={columnsOf(order)}
          rows={order.lines}
          rowId={(l) => String(l.lineNo)}
          searchable={false}
          pageSize={100}
        />
        {deliveries.length > 0 && (
          <Section title={msg("menu.sales.deliveries")}>
            <DataTable
              label={msg("menu.sales.deliveries")}
              columns={deliveryColumns(true)}
              rows={deliveries}
              rowId={(r) => r.id}
              onRowClick={(r) => open(`${paths.deliveries}/${r.id}`)}
              searchable={false}
            />
          </Section>
        )}
        {invoices.length > 0 && (
          <Section title={msg("menu.sales.sales_invoices")}>
            <DataTable
              label={msg("menu.sales.sales_invoices")}
              columns={invoiceColumns()}
              rows={invoices}
              rowId={(i) => i.id}
              onRowClick={(i) => open(`${paths.invoices}/${i.id}`)}
              searchable={false}
            />
          </Section>
        )}
        {returns.length > 0 && (
          <Section title={msg("menu.sales.returns")}>
            <DataTable
              label={msg("menu.sales.returns")}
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
