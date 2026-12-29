"use client";

import { useQuery } from "@tanstack/react-query";
import { useEffect } from "react";
import { payables } from "@/components/ledger/trade";
import { QueryState } from "@/components/query-state";
import { Card, CardBody, type Column, DataTable, Facts, PageHeader, TextLink } from "@/components/ui";
import { ScreenLink, useCan, useScreenTab } from "@/components/workspace/workspace";
import { purchasingApi, type SupplierInvoice } from "@/lib/api/procurement/purchasing";
import { formatDate, formatMoney, formatNumber } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { SupplierName } from "./pickers";
import { OrderLink } from "./shared";

export default function SupplierInvoiceScreen() {
  const id = useScreenTab().params.id ?? "";
  const invoice = useQuery({ queryKey: ["proc", "invoice", id], queryFn: () => purchasingApi.invoice(id) });
  return <QueryState query={invoice}>{(i) => <InvoicePage invoice={i} />}</QueryState>;
}

function InvoicePage({ invoice }: { invoice: SupplierInvoice }) {
  const { setTitle } = useScreenTab();
  useEffect(() => setTitle(invoice.number), [setTitle, invoice.number]);
  const seesBills = useCan("fin.ap.view");
  const { data: order } = useQuery({
    queryKey: ["proc", "order", invoice.orderId],
    queryFn: () => purchasingApi.order(invoice.orderId),
  });
  const names = new Map(order?.lines.map((l) => [l.lineNo, l.description]));
  const columns: Column<SupplierInvoice["lines"][number]>[] = [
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
      <PageHeader title={invoice.number} description={msg("pi.billBody")} />
      <div className="space-y-6">
        <Card>
          <CardBody>
            <Facts
              items={[
                { label: msg("ap.party"), value: <SupplierName code={invoice.supplierCode} /> },
                { label: msg("doc.partyNumber"), value: invoice.supplierInvoiceNumber },
                { label: msg("pi.date"), value: formatDate(invoice.invoiceDate) },
                {
                  label: msg("po.one"),
                  value: <OrderLink id={invoice.orderId} number={invoice.orderNumber} />,
                },
                {
                  label: msg("ap.document"),
                  value: seesBills ? (
                    <TextLink asChild>
                      <ScreenLink href={`${payables.paths.documents}/${invoice.billId}`}>
                        {invoice.billNumber}
                      </ScreenLink>
                    </TextLink>
                  ) : (
                    invoice.billNumber
                  ),
                },
                {
                  label: msg("pi.gross"),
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
