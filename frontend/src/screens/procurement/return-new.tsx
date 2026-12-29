"use client";

import { useQuery } from "@tanstack/react-query";
import { type Returnable, ReturnEntry } from "@/components/orders/return-entry";
import { QueryState } from "@/components/query-state";
import { PageHeader, toast } from "@/components/ui";
import { useScreenTab } from "@/components/workspace/workspace";
import { purchasingApi } from "@/lib/api/procurement/purchasing";
import { msg } from "@/lib/i18n/msg";
import { paths, toInvoice } from "./shared";

async function load(id: string): Promise<Returnable> {
  const receipt = await purchasingApi.receipt(id);
  const [order, invoices, returns] = await Promise.all([
    purchasingApi.order(receipt.orderId),
    purchasingApi.invoices(receipt.orderId),
    purchasingApi.returns(receipt.orderId),
  ]);
  return {
    ...receipt,
    invoices: invoices.map((i) => ({ ...i, label: `${i.supplierInvoiceNumber} (${i.billNumber})` })),
    earlier: returns.map((r) => ({ ...r, movementId: r.receiptId })),
    uninvoiced: new Map(order.lines.map((l) => [l.lineNo, toInvoice(l)])),
  };
}

export default function NewReturnScreen() {
  const id = useScreenTab().params.id ?? "";
  const from = useQuery({ queryKey: ["proc", "return-of", id], queryFn: () => load(id) });
  return (
    <>
      <PageHeader
        title={msg("prt.new")}
        description={from.data && msg("prt.new.intro", { number: from.data.number })}
      />
      <QueryState query={from}>
        {(f) => (
          <ReturnEntry
            from={f}
            invoiceLabel={msg("prt.invoice")}
            dateLabel={msg("prt.date")}
            reasonHint={msg("prt.reasonHint")}
            movedLabel={msg("po.received")}
            refresh={[["proc"], ["inv"], ["ledger"]]}
            save={async ({ lines, ...entered }) => {
              const saved = await purchasingApi.createReturn({
                receiptId: f.id,
                ...entered,
                lines: lines.map(({ lineNo, quantity }) => ({ lineNo, quantity })),
              });
              if (saved.status === "Pending")
                toast.success(msg("doc.sentForApproval", { number: saved.number }));
              else if (saved.postedAt) toast.success(msg("prt.saved", { number: saved.number }));
              return `${paths.returns}/${saved.id}`;
            }}
          />
        )}
      </QueryState>
    </>
  );
}
