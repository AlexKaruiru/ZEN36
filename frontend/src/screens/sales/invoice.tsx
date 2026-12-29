"use client";

import { useQuery } from "@tanstack/react-query";
import { useEffect } from "react";
import { receivables } from "@/components/ledger/trade";
import { QueryState } from "@/components/query-state";
import { Card, CardBody, type Column, DataTable, Facts, PageHeader, TextLink } from "@/components/ui";
import { ScreenLink, useCan, useScreenTab } from "@/components/workspace/workspace";
import { type SalesInvoice, sellingApi } from "@/lib/api/sales/selling";
import { formatDate, formatMoney, formatNumber } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { CustomerName } from "./pickers";
import { OrderLink } from "./shared";

export default function SalesInvoiceScreen() {
  const id = useScreenTab().params.id ?? "";
  const invoice = useQuery({ queryKey: ["sales", "invoice", id], queryFn: () => sellingApi.invoice(id) });
  return <QueryState query={invoice}>{(i) => <InvoicePage invoice={i} />}</QueryState>;
}

function InvoicePage({ invoice }: { invoice: SalesInvoice }) {
  const { setTitle } = useScreenTab();
  useEffect(() => setTitle(invoice.number), [setTitle, invoice.number]);
  const seesReceivables = useCan("fin.ar.view");
  const { data: order } = useQuery({
    queryKey: ["sales", "order", invoice.orderId],
    queryFn: () => sellingApi.order(invoice.orderId),
  });
  const names = new Map(order?.lines.map((l) => [l.lineNo, l.description]));
  const columns: Column<SalesInvoice["lines"][number]>[] = [
    {
      id: "line",
      accessorFn: (l) => names.get(l.orderLineNo) ?? String(l.orderLineNo),
      header: msg("doc.line"),
      meta: { primary: true },
    },
    {
      accessorKey: "quantity",
      header: msg("doc.quantity"),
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
  return (
    <>
      <PageHeader title={invoice.number} description={msg("si.arBody")} />
      <div className="space-y-6">
        <Card>
          <CardBody>
            <Facts
              items={[
                {
                  label: msg("ar.party"),
                  value: <CustomerName code={invoice.customerCode} />,
                },
                { label: msg("si.date"), value: formatDate(invoice.invoiceDate) },
                {
                  label: msg("so.one"),
                  value: <OrderLink id={invoice.orderId} number={invoice.orderNumber} />,
                },
                {
                  label: msg("si.arInvoice"),
                  value: seesReceivables ? (
                    <TextLink asChild>
                      <ScreenLink href={`${receivables.paths.documents}/${invoice.arInvoiceId}`}>
                        {invoice.arInvoiceNumber}
                      </ScreenLink>
                    </TextLink>
                  ) : (
                    invoice.arInvoiceNumber
                  ),
                },
                {
                  label: msg("si.gross"),
                  value: `${formatMoney(invoice.grossTotal)} ${order?.currencyCode ?? ""}`,
                },
                { label: msg("approval.enteredBy"), value: invoice.createdBy },
              ]}
            />
          </CardBody>
        </Card>
        <DataTable
          label={msg("order.lines")}
          columns={columns}
          rows={invoice.lines}
          rowId={(l) => String(l.orderLineNo)}
          searchable={false}
          pageSize={100}
        />
      </div>
    </>
  );
}
