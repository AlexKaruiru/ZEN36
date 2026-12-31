"use client";

import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { ProblemMessage } from "@/components/problem-message";
import { Button, Dialog, Field, Input } from "@/components/ui";
import { type HeldLine, type HeldSale, posApi, type TillCatalog } from "@/lib/api/pos/pos";
import { toProblem } from "@/lib/api/problem";
import { formatDateTime, formatMoney } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { basketTotal, lineName, offersFor, recall } from "./basket";

const key = ["pos", "held"];

/** Asked again and again: another till may hold or take one back at any moment. */
export const useHeldSales = (shiftId: string) =>
  useQuery({ queryKey: [...key, shiftId], queryFn: () => posApi.held(shiftId), refetchInterval: 30_000 });

/** Sets the basket aside. */
export function HoldDialog({
  shiftId,
  reference,
  lines,
  onClose,
  onDone,
}: {
  shiftId: string;
  reference: string;
  lines: HeldLine[];
  onClose: () => void;
  onDone: () => void;
}) {
  const [note, setNote] = useState("");
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("held.hold.title")}
      description={msg("held.hold.body")}
      submitLabel={msg("held.hold")}
      action={() => posApi.hold(shiftId, { clientReference: reference, note: note.trim() || null, lines })}
      refresh={[key]}
      onDone={onDone}
    >
      <Field label={msg("held.note")} hint={msg("held.noteHint")}>
        <Input value={note} maxLength={100} onChange={(e) => setNote(e.target.value)} />
      </Field>
    </ActionDialog>
  );
}

/** Baskets set aside at the tills of this shop: take one back, or discard it when its customer left. */
export function HeldSalesDialog({
  shiftId,
  held,
  catalog,
  mayChangePrices,
  basketIsEmpty,
  onClose,
  onRecalled,
}: {
  shiftId: string;
  held: HeldSale[];
  catalog: TillCatalog;
  mayChangePrices: boolean;
  basketIsEmpty: boolean;
  onClose: () => void;
  onRecalled: (sale: HeldSale) => void;
}) {
  const queries = useQueryClient();
  const [discarding, setDiscarding] = useState<HeldSale | null>(null);
  const take = useMutation({
    mutationFn: (id: string) => posApi.recall(shiftId, id),
    onSuccess: onRecalled,
    onSettled: () => queries.invalidateQueries({ queryKey: key }), // also when another till was first
  });
  if (discarding)
    return (
      <ActionDialog
        open
        onClose={() => setDiscarding(null)}
        title={msg("held.discard.title")}
        description={msg("held.discard.body")}
        submitLabel={msg("held.discard")}
        danger
        action={() => posApi.discardHeld(shiftId, discarding.id)}
        refresh={[key]}
      />
    );
  return (
    <Dialog
      open
      onOpenChange={(isOpen) => !isOpen && onClose()}
      title={msg("held.title")}
      description={msg(basketIsEmpty ? "held.body" : "held.finishFirst")}
    >
      <div className="space-y-4 pb-3">
        <ProblemMessage problem={take.error ? toProblem(take.error) : null} />
        {held.length === 0 && <p className="text-muted text-sm">{msg("held.none")}</p>}
        <ul className="divide-y divide-line">
          {held.map((sale) => {
            const { lines } = recall(sale.lines, catalog.items, mayChangePrices);
            const name = sale.note ?? msg("held.unnamed", { till: sale.tillCode });
            return (
              <li key={sale.id} aria-label={name} className="space-y-2 py-3 first:pt-0">
                <div className="flex items-start justify-between gap-3">
                  <span className="min-w-0">
                    <span className="block break-words font-medium">{name}</span>
                    <span className="block text-muted text-sm">
                      {msg("held.by", {
                        time: formatDateTime(sale.heldAt),
                        till: sale.tillCode,
                        name: sale.heldBy,
                      })}
                    </span>
                  </span>
                  <span className="font-semibold tabular-nums">
                    {formatMoney(basketTotal(lines, offersFor(lines, catalog)))}
                  </span>
                </div>
                <p className="line-clamp-2 text-sm">
                  {lines.map((l) => `${l.quantity} × ${lineName(l)}`).join(", ")}
                </p>
                <div className="flex gap-2 [&>button]:max-sm:flex-1">
                  <Button
                    size="sm"
                    disabled={!basketIsEmpty || take.isPending}
                    loading={take.isPending && take.variables === sale.id}
                    onClick={() => take.mutate(sale.id)}
                  >
                    {msg("held.recall")}
                  </Button>
                  <Button
                    size="sm"
                    variant="secondary"
                    disabled={take.isPending}
                    onClick={() => setDiscarding(sale)}
                  >
                    {msg("held.discard")}
                  </Button>
                </div>
              </li>
            );
          })}
        </ul>
      </div>
    </Dialog>
  );
}
