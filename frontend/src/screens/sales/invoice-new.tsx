"use client";

import { useState } from "react";
import { estimate, Totals } from "@/components/ledger/document-lines";
import { useTaxCodes } from "@/components/ledger/pickers";
import { OrderEntry } from "@/components/orders/order-entry";
import { Field, Input, toast } from "@/components/ui";
import { sellingApi } from "@/lib/api/sales/selling";
import { today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { canInvoice, paths, toInvoice, useOrders } from "./shared";

export default function NewSalesInvoiceScreen() {
  const [invoiceDate, setInvoiceDate] = useState(today);
  const orders = useOrders();
  const { data: taxCodes } = useTaxCodes();
  return (
    <OrderEntry
      title={msg("si.new")}
      intro={msg("si.new.intro")}
      orders={orders}
      orderLabel={msg("so.one")}
      partyName={(o) => o.customerName}
      refresh={[["sales"], ["ledger"]]}
      eligible={canInvoice}
      openOf={toInvoice}
      openLabel={msg("si.notInvoiced")}
      quantityLabel={msg("si.now")}
      withPrices
      submitLabel={msg("si.save")}
      footer={(entered, order) => (
        <div className="flex flex-col gap-4 sm:flex-row sm:items-start sm:justify-between">
          <p className="max-w-md text-muted text-sm">{msg("si.priceNote")}</p>
          {/* Without the tax codes the total would be wrong. */}
          {taxCodes && (
            <Totals
              {...estimate(
                entered.map(({ line, quantity }) => ({
                  quantity: String(quantity),
                  unitPrice: String(line.unitPrice),
                  taxCode: line.taxCode ?? "",
                })),
                taxCodes,
              )}
              currency={order.currencyCode}
            />
          )}
        </div>
      )}
      save={async (order, entered) => {
        const saved = await sellingApi.createInvoice({
          orderId: order.id,
          invoiceDate,
          lines: entered.map(({ line, quantity }) => ({
            lineNo: line.lineNo,
            quantity,
          })),
        });
        toast.success(msg("si.done", { number: saved.number, invoice: saved.arInvoiceNumber }));
        return `${paths.invoices}/${saved.id}`;
      }}
    >
      <Field label={msg("si.date")} required>
        <Input type="date" value={invoiceDate} onChange={(e) => setInvoiceDate(e.target.value)} />
      </Field>
    </OrderEntry>
  );
}
