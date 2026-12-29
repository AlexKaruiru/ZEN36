"use client";

import { useQuery } from "@tanstack/react-query";
import { useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { QueryState } from "@/components/query-state";
import { AmountInput, Button, type Column, DataTable, Field, Input, Section, toast } from "@/components/ui";
import { useCan, useWorkspace } from "@/components/workspace/workspace";
import type { CreditUse, OpenCredit, Refund } from "@/lib/api/ledger/trade";
import { formatDate, formatMoney, parseAmount, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { type Allocations, AllocationTable, allocated } from "./allocations";
import { AccountSelect } from "./pickers";
import type { Side } from "./trade";

/** Credit left over, as far as it takes to use or refund it. */
export type Credit = Pick<OpenCredit, "kind" | "id" | "number" | "partyCode" | "currencyCode" | "available">;

/** What can be done with credit that is left: settle invoices or bills with it, or refund it. Nothing when none is left. */
export function CreditActions({ side, credit, size }: { side: Side; credit: Credit; size?: "sm" }) {
  const canEdit = useCan(`fin.${side.key}.edit`);
  const [dialog, setDialog] = useState<"use" | "refund" | null>(null);
  if (!canEdit || credit.available <= 0) return null;
  const close = () => setDialog(null);
  return (
    <>
      <Button variant="secondary" size={size} onClick={() => setDialog("use")}>
        {msg("credit.use")}
      </Button>
      <Button variant="secondary" size={size} onClick={() => setDialog("refund")}>
        {msg("credit.refund")}
      </Button>
      {dialog === "use" && <UseCreditDialog side={side} credit={credit} onClose={close} />}
      {dialog === "refund" && <RefundDialog side={side} credit={credit} onClose={close} />}
    </>
  );
}

interface DialogProps {
  side: Side;
  credit: Credit;
  onClose: () => void;
}

function UseCreditDialog({ side, credit, onClose }: DialogProps) {
  const [date, setDate] = useState(today);
  const [allocations, setAllocations] = useState<Allocations>({});
  const unpaid = useQuery({
    queryKey: ["ledger", side.key, "documents", { party: credit.partyCode, openOnly: true }],
    queryFn: () => side.api.documents({ party: credit.partyCode, openOnly: true }),
  });
  const total = allocated(allocations);
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("credit.useTitle", { number: credit.number })}
      description={msg("credit.useBody", {
        amount: `${formatMoney(credit.available)} ${credit.currencyCode}`,
      })}
      submitLabel={msg("credit.use")}
      disabled={!(total > 0) || total > credit.available}
      action={() =>
        side.api.spendCredit({
          kind: credit.kind,
          sourceId: credit.id,
          date,
          allocations: Object.entries(allocations)
            .map(([documentId, text]) => ({ documentId, amount: parseAmount(text) }))
            .filter((a) => a.amount > 0),
        })
      }
      refresh={[["ledger"]]}
      onDone={() => toast.success(msg("credit.used", { amount: formatMoney(total), number: credit.number }))}
    >
      <Field label={msg("credit.date")} required>
        <Input type="date" value={date} onChange={(e) => setDate(e.target.value)} />
      </Field>
      <QueryState query={unpaid}>
        {(documents) =>
          documents.length === 0 ? (
            <p className="text-muted text-sm">{msg(`${side.key}.nothingUnpaid`)}</p>
          ) : (
            <AllocationTable
              documents={documents}
              amount={credit.available}
              value={allocations}
              onChange={setAllocations}
              restNote={msg("credit.stays")}
            />
          )
        }
      </QueryState>
    </ActionDialog>
  );
}

/** `correcting`: a refund that still waits for approval; `credit.available` then says what it may come to. */
export function RefundDialog({ side, credit, onClose, correcting }: DialogProps & { correcting?: Refund }) {
  const { open } = useWorkspace();
  const [draft, setDraft] = useState(() => ({
    date: correcting?.date ?? today(),
    amount: (correcting?.amount ?? credit.available).toFixed(2),
    bankAccountCode: correcting?.bankAccountCode ?? "",
    reference: correcting?.reference ?? "",
  }));
  const set = (patch: Partial<typeof draft>) => setDraft((d) => ({ ...d, ...patch }));
  const amount = parseAmount(draft.amount) || 0;
  const tooMuch = amount > credit.available;
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={
        correcting
          ? msg("correct.title", { number: correcting.number })
          : msg("credit.refundTitle", { number: credit.number })
      }
      description={msg(`${side.key}.refundBody`)}
      submitLabel={msg(correcting ? "correct.save" : "credit.saveRefund")}
      disabled={!(amount > 0) || tooMuch}
      action={() =>
        side.api.saveRefund(correcting?.id ?? null, {
          kind: credit.kind,
          sourceId: credit.id,
          date: draft.date,
          amount,
          bankAccountCode: draft.bankAccountCode,
          reference: draft.reference || null,
        })
      }
      refresh={[["ledger"]]}
      onDone={(saved) => {
        toast.success(
          msg(saved.status === "Pending" ? "doc.sentForApproval" : "doc.saved", { number: saved.number }),
        );
        if (!correcting) open(`${side.paths.refunds}/${saved.id}`);
      }}
    >
      <Field label={msg("ledger.journal.date")} required>
        <Input type="date" value={draft.date} onChange={(e) => set({ date: e.target.value })} />
      </Field>
      <Field
        label={`${msg("doc.amount")} (${credit.currencyCode})`}
        required
        error={tooMuch ? msg("credit.refundTooMuch", { amount: formatMoney(credit.available) }) : undefined}
      >
        <AmountInput value={draft.amount} onChange={(e) => set({ amount: e.target.value })} />
      </Field>
      <Field label={msg(`${side.key}.refundBank`)} required>
        <AccountSelect
          by="code"
          type="Asset"
          value={draft.bankAccountCode}
          onChange={(bankAccountCode) => set({ bankAccountCode })}
        />
      </Field>
      <Field label={msg("ledger.journal.reference")} hint={msg(`${side.key}.settlementReferenceHint`)}>
        <Input value={draft.reference} maxLength={50} onChange={(e) => set({ reference: e.target.value })} />
      </Field>
    </ActionDialog>
  );
}

/**
 * Where the credit of a receipt, payment or note went, or (on an invoice, bill or refund) which credit it was settled with.
 * Nothing while there is none.
 */
export function CreditUses({ side, recordId }: { side: Side; recordId: string }) {
  const { open } = useWorkspace();
  const { data: uses = [] } = useQuery({
    queryKey: ["ledger", side.key, "credit-uses", recordId],
    queryFn: () => side.api.creditUses(recordId),
  });
  if (uses.length === 0) return null;
  const columns: Column<CreditUse>[] = [
    {
      accessorKey: "date",
      header: msg("credit.date"),
      cell: ({ row }) => formatDate(row.original.date),
    },
    { accessorKey: "sourceNumber", header: msg("credit.from"), meta: { primary: true } },
    { accessorKey: "targetNumber", header: msg("credit.usedFor") },
    {
      accessorKey: "amount",
      header: msg("doc.amount"),
      meta: { numeric: true },
      cell: ({ row }) => formatMoney(row.original.amount),
    },
  ];
  /** The other end: this record is one of the two. */
  const pathOf = (u: CreditUse) => {
    if (u.sourceId !== recordId) {
      return `${u.sourceKind === "Note" ? side.paths.notes : side.paths.settlements}/${u.sourceId}`;
    }
    return u.refundId ? `${side.paths.refunds}/${u.refundId}` : `${side.paths.documents}/${u.documentId}`;
  };
  return (
    <Section title={msg("credit.uses")}>
      <DataTable
        label={msg("credit.uses")}
        columns={columns}
        rows={uses}
        rowId={(u) => u.id}
        onRowClick={(u) => open(pathOf(u))}
        searchable={false}
      />
    </Section>
  );
}
