"use client";

import { useQuery, useQueryClient } from "@tanstack/react-query";
import { useEffect } from "react";
import { ApprovalActions, approvalFacts } from "@/components/approval-actions";
import { EmailButton } from "@/components/documents/email";
import { PreviewButton } from "@/components/documents/preview";
import { partyEmail, receivables } from "@/components/ledger/trade";
import { PostAgain, PostingAlert, PostingBadge } from "@/components/posting";
import { QueryState } from "@/components/query-state";
import { Button, Card, CardBody, type Column, DataTable, Facts, PageHeader } from "@/components/ui";
import { useCan, useScreenTab, useWorkspace } from "@/components/workspace/workspace";
import { type Delivery, sellingApi } from "@/lib/api/sales/selling";
import { markOf } from "@/lib/documents/approval";
import { formatDate, formatMoney, formatNumber } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { deliveryPaper } from "./papers";
import { OrderLink, paths } from "./shared";

const refresh = [["sales"], ["inv"], ["ledger"]];

const columns: Column<Delivery["lines"][number]>[] = [
  { accessorKey: "description", header: msg("doc.line"), meta: { primary: true } },
  { accessorKey: "itemCode", header: msg("stock.item") },
  {
    accessorKey: "quantity",
    header: msg("so.delivered"),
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

export default function DeliveryScreen() {
  const id = useScreenTab().params.id ?? "";
  const delivery = useQuery({ queryKey: ["sales", "delivery", id], queryFn: () => sellingApi.delivery(id) });
  return <QueryState query={delivery}>{(r) => <DeliveryPage delivery={r} />}</QueryState>;
}

function DeliveryPage({ delivery }: { delivery: Delivery }) {
  const { setTitle } = useScreenTab();
  useEffect(() => setTitle(delivery.number), [setTitle, delivery.number]);
  const queries = useQueryClient();
  const { open } = useWorkspace();
  const canReturn = useCan("sales.deliveries.edit");
  const theOrder = () =>
    queries.ensureQueryData({
      queryKey: ["sales", "order", delivery.orderId],
      queryFn: () => sellingApi.order(delivery.orderId),
    });
  const asPaper = async () => deliveryPaper(delivery, (await theOrder()).customerName);
  return (
    <>
      <PageHeader
        title={
          <span className="flex items-center gap-3">
            {delivery.number}
            <PostingBadge record={delivery} done={msg("dn.delivered")} />
          </span>
        }
        description={delivery.notes}
        actions={
          <>
            <PreviewButton of={asPaper} />
            <EmailButton
              of={asPaper}
              to={async () => partyEmail(queries, receivables, (await theOrder()).customerCode)}
              mark={markOf(delivery)}
            />
            {canReturn && delivery.postedAt && (
              <Button variant="secondary" onClick={() => open(`${paths.deliveries}/${delivery.id}/return`)}>
                {msg("srt.fromDelivery")}
              </Button>
            )}
            <ApprovalActions
              name={delivery.number}
              record={delivery}
              permission="sales.deliveries.approve"
              effect={msg("dn.approveEffect")}
              approve={(remarks) => sellingApi.decideDelivery(delivery.id, "approve", remarks)}
              reject={(remarks) => sellingApi.decideDelivery(delivery.id, "reject", remarks)}
              refresh={refresh}
            />
            <PostAgain
              record={delivery}
              permission="sales.deliveries.approve"
              post={() => sellingApi.postDelivery(delivery.id)}
              refresh={refresh}
            />
          </>
        }
      />
      <div className="space-y-6">
        <PostingAlert record={delivery} />
        <Card>
          <CardBody>
            <Facts
              items={[
                {
                  label: msg("so.one"),
                  value: <OrderLink id={delivery.orderId} number={delivery.orderNumber} />,
                },
                { label: msg("dn.date"), value: formatDate(delivery.date) },
                { label: msg("stock.warehouse"), value: delivery.warehouseCode },
                { label: msg("dn.stockDocument"), value: delivery.stockDocumentNumber },
                ...approvalFacts(delivery),
              ]}
            />
          </CardBody>
        </Card>
        <DataTable
          label={msg("order.lines")}
          columns={columns}
          rows={delivery.lines}
          rowId={(l) => String(l.orderLineNo)}
          searchable={false}
          pageSize={100}
        />
      </div>
    </>
  );
}
