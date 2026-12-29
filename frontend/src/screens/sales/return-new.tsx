"use client";

import { useQuery } from "@tanstack/react-query";
import { type Returnable, ReturnEntry } from "@/components/orders/return-entry";
import { QueryState } from "@/components/query-state";
import { PageHeader, toast } from "@/components/ui";
import { useScreenTab } from "@/components/workspace/workspace";
import { sellingApi } from "@/lib/api/sales/selling";
import { msg } from "@/lib/i18n/msg";
import { paths, toInvoice } from "./shared";

async function load(id: string): Promise<Returnable & { warehouse: string }> {
  const delivery = await sellingApi.delivery(id);
  const [order, invoices, returns] = await Promise.all([
    sellingApi.order(delivery.orderId),
    sellingApi.invoices(delivery.orderId),
    sellingApi.returns(delivery.orderId),
  ]);
  return {
    ...delivery,
    warehouse: delivery.warehouseCode ?? "",
    invoices: invoices.map((i) => ({ ...i, label: `${i.number} (${i.arInvoiceNumber})` })),
    earlier: returns.map((r) => ({ ...r, movementId: r.deliveryId })),
    uninvoiced: new Map(order.lines.map((l) => [l.lineNo, toInvoice(l)])),
  };
}

export default function NewReturnScreen() {
  const id = useScreenTab().params.id ?? "";
  const from = useQuery({ queryKey: ["sales", "return-of", id], queryFn: () => load(id) });
  return (
    <>
      <PageHeader
        title={msg("srt.new")}
        description={from.data && msg("srt.new.intro", { number: from.data.number })}
      />
      <QueryState query={from}>
        {(f) => (
          <ReturnEntry
            from={f}
            invoiceLabel={msg("srt.invoice")}
            dateLabel={msg("srt.date")}
            reasonHint={msg("srt.reasonHint")}
            movedLabel={msg("so.delivered")}
            goodAgain={(quantity) => msg("srt.goodAgain", { quantity, warehouse: f.warehouse })}
            refresh={[["sales"], ["inv"], ["ledger"]]}
            save={async (entered) => {
              const saved = await sellingApi.createReturn({ deliveryId: f.id, ...entered });
              if (saved.status === "Pending")
                toast.success(msg("doc.sentForApproval", { number: saved.number }));
              else if (saved.postedAt) toast.success(msg("srt.saved", { number: saved.number }));
              return `${paths.returns}/${saved.id}`;
            }}
          />
        )}
      </QueryState>
    </>
  );
}
