"use client";

import { useState } from "react";
import { BatchLines } from "@/components/inventory/batch-lines";
import { OrderEntry } from "@/components/orders/order-entry";
import { Field, Input, toast } from "@/components/ui";
import { useScreenTab } from "@/components/workspace/workspace";
import { purchasingApi } from "@/lib/api/procurement/purchasing";
import { type BatchLine, emptyBatch, toBatches } from "@/lib/batches";
import { today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { useChoices } from "./pickers";
import { canReceive, paths, toReceive, useOrders } from "./shared";

export default function NewReceiptScreen() {
  const [date, setDate] = useState(today);
  const [notes, setNotes] = useState("");
  const orders = useOrders(true);
  const { data: choices } = useChoices();
  const { setUnsaved } = useScreenTab();
  /** By order and line number. */
  const [batches, setBatches] = useState<Record<string, BatchLine[]>>({});
  const inBatches = new Set(choices?.items.filter((i) => i.tracksBatches).map((i) => i.code));
  const batchesOf = (orderId: string, lineNo: number) => batches[`${orderId} ${lineNo}`] ?? [emptyBatch()];
  return (
    <OrderEntry
      title={msg("grn.new")}
      intro={msg("grn.new.intro")}
      eligible={canReceive}
      orders={orders}
      orderLabel={msg("po.one")}
      partyName={(o) => o.supplierName}
      refresh={[["proc"], ["inv"], ["ledger"]]}
      openOf={toReceive}
      openLabel={msg("po.stillToCome")}
      quantityLabel={msg("grn.now")}
      submitLabel={msg("grn.save")}
      below={(line, order, quantity) =>
        line.itemCode &&
        inBatches.has(line.itemCode) && (
          <BatchLines
            name={line.description}
            value={batchesOf(order.id, line.lineNo)}
            onChange={(next) => {
              setBatches((all) => ({ ...all, [`${order.id} ${line.lineNo}`]: next }));
              setUnsaved(true);
            }}
            total={quantity}
          />
        )
      }
      save={async (order, entered) => {
        const saved = await purchasingApi.createReceipt({
          orderId: order.id,
          date,
          notes: notes || null,
          lines: entered.map(({ line, quantity }) => ({
            lineNo: line.lineNo,
            quantity,
            batches:
              line.itemCode && inBatches.has(line.itemCode)
                ? toBatches(batchesOf(order.id, line.lineNo), quantity)
                : [],
          })),
        });
        if (saved.status === "Pending") toast.success(msg("doc.sentForApproval", { number: saved.number }));
        else if (saved.postedAt) toast.success(msg("grn.done", { number: saved.number }));
        setNotes("");
        setBatches({});
        return `${paths.receipts}/${saved.id}`;
      }}
    >
      <Field label={msg("grn.date")} required>
        <Input type="date" value={date} onChange={(e) => setDate(e.target.value)} />
      </Field>
      <Field label={msg("doc.notes")} hint={msg("grn.notesHint")}>
        <Input value={notes} maxLength={500} onChange={(e) => setNotes(e.target.value)} />
      </Field>
    </OrderEntry>
  );
}
