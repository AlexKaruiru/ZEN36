"use client";

import { useState } from "react";
import { useBalances } from "@/components/inventory/pickers";
import { OrderEntry } from "@/components/orders/order-entry";
import { Field, Input, toast } from "@/components/ui";
import { useCan } from "@/components/workspace/workspace";
import { sellingApi } from "@/lib/api/sales/selling";
import { formatNumber, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { canDeliver, paths, toDeliver, useOrders } from "./shared";

export default function NewDeliveryScreen() {
  const [date, setDate] = useState(today);
  const [notes, setNotes] = useState("");
  const orders = useOrders(true);
  // Only a help while typing: the stock itself is checked when the delivery is approved.
  const { data: balances } = useBalances({}, useCan("inv.stock.view"));
  const onHand = (itemCode: string, warehouse: string | null) =>
    balances?.find((b) => b.itemCode === itemCode && b.warehouseCode === warehouse)?.quantity ?? 0;
  return (
    <OrderEntry
      title={msg("dn.new")}
      intro={msg("dn.new.intro")}
      eligible={canDeliver}
      orders={orders}
      orderLabel={msg("so.one")}
      partyName={(o) => o.customerName}
      refresh={[["sales"], ["inv"], ["ledger"]]}
      openOf={toDeliver}
      note={(line, order) =>
        balances && line.itemCode
          ? msg("dn.onHand", { quantity: formatNumber(onHand(line.itemCode, order.warehouseCode)) })
          : undefined
      }
      openLabel={msg("so.stillToCome")}
      quantityLabel={msg("dn.now")}
      submitLabel={msg("dn.save")}
      save={async (order, entered) => {
        const saved = await sellingApi.createDelivery({
          orderId: order.id,
          date,
          notes: notes || null,
          lines: entered.map((e) => ({ lineNo: e.line.lineNo, quantity: e.quantity })),
        });
        if (saved.status === "Pending") toast.success(msg("doc.sentForApproval", { number: saved.number }));
        else if (saved.postedAt) toast.success(msg("dn.done", { number: saved.number }));
        setNotes("");
        return `${paths.deliveries}/${saved.id}`;
      }}
    >
      <Field label={msg("dn.date")} required>
        <Input type="date" value={date} onChange={(e) => setDate(e.target.value)} />
      </Field>
      <Field label={msg("doc.notes")} hint={msg("dn.notesHint")}>
        <Input value={notes} maxLength={500} onChange={(e) => setNotes(e.target.value)} />
      </Field>
    </OrderEntry>
  );
}
