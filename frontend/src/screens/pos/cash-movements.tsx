"use client";

import { useQuery } from "@tanstack/react-query";
import { useRef, useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { QueryState } from "@/components/query-state";
import {
  AmountInput,
  Badge,
  Button,
  type Column,
  DataTable,
  EmptyState,
  Field,
  Input,
  Section,
  Select,
  Textarea,
  toast,
} from "@/components/ui";
import { useCan } from "@/components/workspace/workspace";
import { type CashMovement, posApi, type Shift } from "@/lib/api/pos/pos";
import { formatDateTime, formatMoney, parseAmount } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { newReference } from "./basket";

export const useCashReasons = () =>
  useQuery({ queryKey: ["pos", "cash-reasons"], queryFn: posApi.cashReasons });

/** Cash to the safe, change from it, a small expense: what the drawer should hold follows. */
export function MoveCashDialog({ shift, onClose }: { shift: Shift; onClose: () => void }) {
  const reasons = useCashReasons();
  const active = (reasons.data ?? []).filter((r) => r.isActive);
  const [code, setCode] = useState("");
  const [amount, setAmount] = useState("");
  const [note, setNote] = useState("");
  // One per dialog: sending it again after a lost answer moves nothing twice.
  const reference = useRef(newReference());
  const reason = active.find((r) => r.code === code);
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("cash.move")}
      description={msg(reasons.data && active.length === 0 ? "cash.askReasons" : "cash.moveBody")}
      submitLabel={msg("cash.record")}
      disabled={!reason || !(parseAmount(amount) > 0)}
      action={() =>
        posApi.moveCash(shift.id, {
          clientReference: reference.current,
          reasonCode: code,
          amount: parseAmount(amount),
          note: note.trim() || null,
        })
      }
      refresh={[["pos"]]}
      onDone={(m) =>
        toast.success(
          msg(m.direction === "Out" ? "cash.wasOut" : "cash.wasIn", {
            amount: formatMoney(m.amount),
            reason: m.reason,
          }),
        )
      }
    >
      <Field label={msg("cash.reason")} required>
        <Select value={code} onChange={(e) => setCode(e.target.value)}>
          <option value="">{msg("cash.pickReason")}</option>
          {(["Out", "In"] as const).map((direction) => (
            <optgroup key={direction} label={msg(`cash.direction.${direction}`)}>
              {active
                .filter((r) => r.direction === direction)
                .map((r) => (
                  <option key={r.code} value={r.code}>
                    {r.name}
                  </option>
                ))}
            </optgroup>
          ))}
        </Select>
      </Field>
      <Field
        label={msg("doc.amount")}
        required
        hint={
          typeof reason?.limit === "number"
            ? msg("cash.atMost", { amount: formatMoney(reason.limit) })
            : undefined
        }
      >
        <AmountInput value={amount} onChange={(e) => setAmount(e.target.value)} />
      </Field>
      <Field label={msg("ledger.col.memo")} hint={msg("cash.noteHint")}>
        <Input value={note} maxLength={200} onChange={(e) => setNote(e.target.value)} />
      </Field>
    </ActionDialog>
  );
}

/** What went into and out of the drawer during the shift; not shown when nothing did. */
export function CashMoved({ shift }: { shift: Shift }) {
  const mayVoid = useCan("pos.sales.void") && shift.status === "Open";
  const [voiding, setVoiding] = useState<CashMovement | null>(null);
  const moved = useQuery({
    queryKey: ["pos", "shift", shift.id, "cash"],
    queryFn: () => posApi.cashMovements(shift.id),
  });
  if (moved.data?.length === 0) return null;
  const columns: Column<CashMovement>[] = [
    { accessorKey: "reason", header: msg("cash.reason"), meta: { primary: true } },
    { accessorKey: "at", header: msg("cash.at"), cell: ({ row }) => formatDateTime(row.original.at) },
    { accessorKey: "by", header: msg("cash.by") },
    { accessorKey: "note", header: msg("ledger.col.memo") },
    {
      id: "in",
      header: msg("shift.cashIn"),
      accessorFn: (m) => (m.direction === "In" ? m.amount : null),
      meta: { numeric: true },
      cell: ({ row: { original: m } }) => m.direction === "In" && <Amount of={m} />,
    },
    {
      id: "out",
      header: msg("shift.cashOut"),
      accessorFn: (m) => (m.direction === "Out" ? m.amount : null),
      meta: { numeric: true },
      cell: ({ row: { original: m } }) => m.direction === "Out" && <Amount of={m} />,
    },
    {
      id: "action",
      header: msg("common.action"),
      enableSorting: false,
      cell: ({ row: { original: m } }) =>
        m.voidReason ? (
          <span className="space-x-2">
            <Badge tone="danger">{msg("sale.voided")}</Badge>
            <span className="text-muted">{m.voidReason}</span>
          </span>
        ) : (
          mayVoid && (
            <Button variant="secondary" size="sm" onClick={() => setVoiding(m)}>
              {msg("cash.void")}
              <span className="sr-only">
                {" "}
                {m.reason} {formatMoney(m.amount)}
              </span>
            </Button>
          )
        ),
    },
  ];
  return (
    <Section title={msg("cash.moved")}>
      <QueryState query={moved}>
        {(rows) => (
          <DataTable
            label={msg("cash.moved")}
            columns={columns}
            rows={rows}
            rowId={(m) => m.id}
            searchable={rows.length > 10}
            empty={<EmptyState title={msg("cash.moved")} />}
          />
        )}
      </QueryState>
      {voiding && <VoidMovement movement={voiding} shift={shift} onClose={() => setVoiding(null)} />}
    </Section>
  );
}

const Amount = ({ of }: { of: CashMovement }) => (
  <span className={of.voidReason ? "text-muted line-through" : undefined}>{formatMoney(of.amount)}</span>
);

function VoidMovement({
  movement,
  shift,
  onClose,
}: {
  movement: CashMovement;
  shift: Shift;
  onClose: () => void;
}) {
  const [reason, setReason] = useState("");
  return (
    <ActionDialog
      open
      danger
      onClose={onClose}
      title={msg("cash.voidOne", { reason: movement.reason, amount: formatMoney(movement.amount) })}
      description={msg("cash.voidBody")}
      submitLabel={msg("cash.void")}
      action={() => posApi.voidCashMovement(shift.id, movement.id, reason.trim())}
      refresh={[["pos"]]}
      onDone={() => toast.success(msg("cash.isVoided"))}
    >
      <Field label={msg("approval.reason")} required>
        <Textarea value={reason} maxLength={500} rows={2} onChange={(e) => setReason(e.target.value)} />
      </Field>
    </ActionDialog>
  );
}
