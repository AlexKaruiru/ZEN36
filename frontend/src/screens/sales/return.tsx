"use client";

import { useQuery } from "@tanstack/react-query";
import { useEffect } from "react";
import { ApprovalActions, approvalFacts } from "@/components/approval-actions";
import { receivables } from "@/components/ledger/trade";
import { PostAgain, PostingAlert, PostingBadge } from "@/components/posting";
import { QueryState } from "@/components/query-state";
import { Card, CardBody, type Column, DataTable, Facts, PageHeader, TextLink } from "@/components/ui";
import { ScreenLink, useCan, useScreenTab } from "@/components/workspace/workspace";
import { type SalesReturn, sellingApi } from "@/lib/api/sales/selling";
import { formatDate, formatMoney, formatNumber } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { CustomerName } from "./pickers";
import { OrderLink, paths } from "./shared";

const refresh = [["sales"], ["inv"], ["ledger"]];

const columns: Column<SalesReturn["lines"][number]>[] = [
  { accessorKey: "description", header: msg("doc.line"), meta: { primary: true } },
  { accessorKey: "itemCode", header: msg("stock.item") },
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
  {
    id: "toStock",
    accessorFn: (l) => (l.itemCode ? msg(l.toStock ? "srt.toStock" : "srt.notToStock") : ""),
    header: msg("srt.goods"),
  },
];

export default function ReturnScreen() {
  const id = useScreenTab().params.id ?? "";
  const found = useQuery({ queryKey: ["sales", "return", id], queryFn: () => sellingApi.salesReturn(id) });
  return <QueryState query={found}>{(r) => <ReturnPage back={r} />}</QueryState>;
}

function ReturnPage({ back }: { back: SalesReturn }) {
  const { setTitle } = useScreenTab();
  useEffect(() => setTitle(back.number), [setTitle, back.number]);
  const seesReceivables = useCan("fin.ar.view");
  const link = (href: string, text: string | null) => (
    <TextLink asChild>
      <ScreenLink href={href}>{text}</ScreenLink>
    </TextLink>
  );
  return (
    <>
      <PageHeader
        title={
          <span className="flex items-center gap-3">
            {back.number}
            <PostingBadge record={back} done={msg("srt.done")} />
          </span>
        }
        description={back.reason}
        actions={
          <>
            <ApprovalActions
              name={back.number}
              record={back}
              permission="sales.deliveries.approve"
              effect={msg("srt.approveEffect")}
              approve={(remarks) => sellingApi.decideReturn(back.id, "approve", remarks)}
              reject={(remarks) => sellingApi.decideReturn(back.id, "reject", remarks)}
              refresh={refresh}
            />
            <PostAgain
              record={back}
              permission="sales.deliveries.approve"
              post={() => sellingApi.postReturn(back.id)}
              refresh={refresh}
            />
          </>
        }
      />
      <div className="space-y-6">
        <PostingAlert record={back} />
        <Card>
          <CardBody>
            <Facts
              items={[
                {
                  label: msg("ar.party"),
                  value: <CustomerName code={back.customerCode} />,
                },
                { label: msg("srt.date"), value: formatDate(back.date) },
                { label: msg("so.one"), value: <OrderLink id={back.orderId} number={back.orderNumber} /> },
                {
                  label: msg("dn.one"),
                  value: link(`${paths.deliveries}/${back.deliveryId}`, back.deliveryNumber),
                },
                {
                  label: msg("srt.invoice"),
                  value: back.invoiceId
                    ? link(`${paths.invoices}/${back.invoiceId}`, back.invoiceNumber)
                    : msg("return.notInvoiced"),
                },
                {
                  label: msg("ar.note"),
                  value:
                    back.creditNoteId && seesReceivables
                      ? link(`${receivables.paths.notes}/${back.creditNoteId}`, back.creditNoteNumber)
                      : back.creditNoteNumber,
                },
                { label: msg("srt.stockDocument"), value: back.stockDocumentNumber },
                ...approvalFacts(back),
              ]}
            />
          </CardBody>
        </Card>
        <DataTable
          label={msg("order.lines")}
          columns={columns}
          rows={back.lines}
          rowId={(l) => String(l.orderLineNo)}
          searchable={false}
          pageSize={100}
        />
      </div>
    </>
  );
}
