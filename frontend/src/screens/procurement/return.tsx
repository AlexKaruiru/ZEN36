"use client";

import { useQuery } from "@tanstack/react-query";
import { useEffect } from "react";
import { ApprovalActions, approvalFacts } from "@/components/approval-actions";
import { payables } from "@/components/ledger/trade";
import { PostAgain, PostingAlert, PostingBadge } from "@/components/posting";
import { QueryState } from "@/components/query-state";
import { Card, CardBody, type Column, DataTable, Facts, PageHeader, TextLink } from "@/components/ui";
import { ScreenLink, useCan, useScreenTab } from "@/components/workspace/workspace";
import { type PurchaseReturn, purchasingApi } from "@/lib/api/procurement/purchasing";
import { formatDate, formatMoney, formatNumber } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { SupplierName } from "./pickers";
import { OrderLink, paths } from "./shared";

const refresh = [["proc"], ["inv"], ["ledger"]];

const columns: Column<PurchaseReturn["lines"][number]>[] = [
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
];

export default function ReturnScreen() {
  const id = useScreenTab().params.id ?? "";
  const found = useQuery({
    queryKey: ["proc", "return", id],
    queryFn: () => purchasingApi.purchaseReturn(id),
  });
  return <QueryState query={found}>{(r) => <ReturnPage back={r} />}</QueryState>;
}

function ReturnPage({ back }: { back: PurchaseReturn }) {
  const { setTitle } = useScreenTab();
  useEffect(() => setTitle(back.number), [setTitle, back.number]);
  const seesPayables = useCan("fin.ap.view");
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
            <PostingBadge record={back} done={msg("prt.done")} />
          </span>
        }
        description={back.reason}
        actions={
          <>
            <ApprovalActions
              name={back.number}
              record={back}
              permission="proc.receipts.approve"
              effect={msg("prt.approveEffect")}
              approve={(remarks) => purchasingApi.decideReturn(back.id, "approve", remarks)}
              reject={(remarks) => purchasingApi.decideReturn(back.id, "reject", remarks)}
              refresh={refresh}
            />
            <PostAgain
              record={back}
              permission="proc.receipts.approve"
              post={() => purchasingApi.postReturn(back.id)}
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
                  label: msg("ap.party"),
                  value: <SupplierName code={back.supplierCode} />,
                },
                { label: msg("prt.date"), value: formatDate(back.date) },
                { label: msg("po.one"), value: <OrderLink id={back.orderId} number={back.orderNumber} /> },
                {
                  label: msg("grn.one"),
                  value: link(`${paths.receipts}/${back.receiptId}`, back.receiptNumber),
                },
                {
                  label: msg("prt.invoice"),
                  value: back.invoiceId
                    ? link(`${paths.invoices}/${back.invoiceId}`, back.invoiceNumber)
                    : msg("return.notInvoiced"),
                },
                {
                  label: msg("ap.note"),
                  value:
                    back.debitNoteId && seesPayables
                      ? link(`${payables.paths.notes}/${back.debitNoteId}`, back.debitNoteNumber)
                      : back.debitNoteNumber,
                },
                { label: msg("prt.stockDocument"), value: back.stockDocumentNumber },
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
