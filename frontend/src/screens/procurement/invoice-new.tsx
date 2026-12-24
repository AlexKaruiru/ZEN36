"use client";

import { useState } from "react";
import { estimate, Totals } from "@/components/ledger/document-lines";
import { useTaxCodes } from "@/components/ledger/pickers";
import { OrderEntry } from "@/components/orders/order-entry";
import { Field, Input, toast } from "@/components/ui";
import { purchasingApi } from "@/lib/api/procurement/purchasing";
import { today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { canInvoice, paths, toInvoice, useOrders } from "./shared";

export default function NewSupplierInvoiceScreen() {
  const [invoiceDate, setInvoiceDate] = useState(today);
  const [number, setNumber] = useState("");
  const orders = useOrders();
  const { data: taxCodes } = useTaxCodes();
  return (
    <OrderEntry
      title={msg("pi.new")}
      intro={msg("pi.new.intro")}
      orders={orders}
      orderLabel={msg("po.one")}
      partyName={(o) => o.supplierName}
      refresh={[["proc"], ["ledger"]]}
      eligible={canInvoice}
      openOf={toInvoice}
      openLabel={msg("pi.notInvoiced")}
      quantityLabel={msg("pi.now")}
      withPrices
      submitLabel={msg("pi.save")}
      footer={(entered, order) => (
        <div className="flex flex-col gap-4 sm:flex-row sm:items-start sm:justify-between">
          <p className="max-w-md text-muted text-sm">{msg("pi.compare")}</p>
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
        const saved = await purchasingApi.createInvoice({
          orderId: order.id,
          supplierInvoiceNumber: number,
          invoiceDate,
          lines: entered.map(({ line, quantity }) => ({
            lineNo: line.lineNo,
            quantity,
            unitPrice: line.unitPrice,
          })),
        });
        toast.success(msg("pi.done", { number: saved.number, bill: saved.billNumber }));
        setNumber("");
        return `${paths.invoices}/${saved.id}`;
      }}
    >
      <Field label={msg("doc.partyNumber")} required>
        <Input value={number} maxLength={50} onChange={(e) => setNumber(e.target.value)} />
      </Field>
      <Field label={msg("pi.date")} required>
        <Input type="date" value={invoiceDate} onChange={(e) => setInvoiceDate(e.target.value)} />
      </Field>
    </OrderEntry>
  );
}
