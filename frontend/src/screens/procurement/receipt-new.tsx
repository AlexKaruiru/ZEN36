"use client";

import { useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { Field, Input, toast } from "@/components/ui";
import { purchasingApi } from "@/lib/api/procurement/purchasing";
import { today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { OrderEntry } from "./order-entry";
import { canReceive, paths, toReceive } from "./shared";

export default function NewReceiptScreen() {
  const [date, setDate] = useState(today);
  const [notes, setNotes] = useState("");
  const queries = useQueryClient();
  return (
    <OrderEntry
      title={msg("grn.new")}
      intro={msg("grn.new.intro")}
      eligible={canReceive}
      openOnly
      openOf={toReceive}
      openLabel={msg("po.stillToCome")}
      quantityLabel={msg("grn.now")}
      submitLabel={msg("grn.save")}
      save={async (order, entered) => {
        const saved = await purchasingApi.createReceipt({
          orderId: order.id,
          date,
          notes: notes || null,
          lines: entered.map((e) => ({ lineNo: e.line.lineNo, quantity: e.quantity })),
        });
        if (saved.status === "Pending") toast.success(msg("doc.sentForApproval", { number: saved.number }));
        else if (saved.postedAt) toast.success(msg("grn.done", { number: saved.number }));
        setNotes("");
        queries.invalidateQueries({ queryKey: ["inv"] });
        queries.invalidateQueries({ queryKey: ["ledger"] });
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
