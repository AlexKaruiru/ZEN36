"use client";

import { useQuery } from "@tanstack/react-query";
import { useState } from "react";
import { useDocumentForm } from "@/components/documents/correct";
import { type Allocations, AllocationTable, allocated } from "@/components/ledger/allocations";
import { AccountSelect } from "@/components/ledger/pickers";
import { PartySelect, type Side, useParties } from "@/components/ledger/trade";
import { ProblemMessage } from "@/components/problem-message";
import { QueryState } from "@/components/query-state";
import { AmountInput, Button, Card, CardBody, CardFooter, Field, Input } from "@/components/ui";
import { useSubmit } from "@/components/use-submit";
import { useScreenTab } from "@/components/workspace/workspace";
import type { Settlement } from "@/lib/api/ledger/trade";
import { parseAmount, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";

const blank = () => ({
  partyCode: "",
  date: today(),
  amount: "",
  bankAccountCode: "",
  reference: "",
});

const draftOf = (s: Settlement): ReturnType<typeof blank> => ({
  partyCode: s.partyCode,
  date: s.date,
  amount: String(s.amount),
  bankAccountCode: s.bankAccountCode,
  reference: s.reference ?? "",
});

export const NewSettlementScreen = ({ side }: { side: Side }) => <SettlementForm side={side} />;

export function CorrectSettlementScreen({ side }: { side: Side }) {
  const id = useScreenTab().params.id ?? "";
  const settlement = useQuery({
    queryKey: ["ledger", side.key, "settlement", id],
    queryFn: () => side.api.settlement(id),
  });
  return <QueryState query={settlement}>{(s) => <SettlementForm side={side} correcting={s} />}</QueryState>;
}

function SettlementForm({ side, correcting }: { side: Side; correcting?: Settlement }) {
  const [settlement, setSettlement] = useState(() => (correcting ? draftOf(correcting) : blank()));
  const [allocations, setAllocations] = useState<Allocations>(() =>
    Object.fromEntries((correcting?.allocations ?? []).map((a) => [a.documentId, a.amount.toFixed(2)])),
  );
  const { busy, problem, run } = useSubmit();
  const form = useDocumentForm(correcting);
  const { setUnsaved } = useScreenTab();
  const { data: parties = [] } = useParties(side);
  const currency = parties.find((c) => c.code === settlement.partyCode)?.currencyCode;
  const amount = parseAmount(settlement.amount) || 0;
  const set = (patch: Partial<typeof settlement>) => setSettlement((r) => ({ ...r, ...patch }));

  const unpaid = useQuery({
    queryKey: ["ledger", side.key, "documents", { party: settlement.partyCode, openOnly: true }],
    queryFn: () => side.api.documents({ party: settlement.partyCode, openOnly: true }),
    enabled: settlement.partyCode !== "",
  });

  const save = run(async () => {
    const request = {
      partyCode: settlement.partyCode,
      date: settlement.date,
      amount,
      bankAccountCode: settlement.bankAccountCode,
      reference: settlement.reference || null,
      allocations: Object.entries(allocations)
        .map(([documentId, text]) => ({ documentId, amount: parseAmount(text) }))
        .filter((a) => a.amount > 0),
    };
    const saved = await (correcting
      ? side.api.correctSettlement(correcting.id, request)
      : side.api.createSettlement(request));
    setSettlement(blank());
    setAllocations({});
    form.done(saved, {
      path: `${side.paths.settlements}/${saved.id}`,
      queryKey: ["ledger", side.key, "settlement", saved.id],
      refresh: [["ledger"]],
      said: msg("doc.saved", { number: saved.number }),
    });
  });

  return (
    <>
      {form.header(msg(`${side.key}.newSettlement`), msg(`${side.key}.newSettlement.intro`))}
      <Card className="max-w-4xl">
        <form onSubmit={save}>
          <CardBody className="space-y-6">
            <div className="grid gap-4 sm:grid-cols-2">
              <Field label={msg(`${side.key}.party`)} required>
                <PartySelect
                  side={side}
                  value={settlement.partyCode}
                  onChange={(partyCode) => {
                    set({ partyCode });
                    setAllocations({}); // the documents of the one chosen before
                  }}
                />
              </Field>
              <Field label={msg("ledger.journal.date")} required>
                <Input type="date" value={settlement.date} onChange={(e) => set({ date: e.target.value })} />
              </Field>
              <Field label={currency ? `${msg("doc.amount")} (${currency})` : msg("doc.amount")} required>
                <AmountInput value={settlement.amount} onChange={(e) => set({ amount: e.target.value })} />
              </Field>
              <Field label={msg(`${side.key}.bank`)} required>
                <AccountSelect
                  by="code"
                  type="Asset"
                  value={settlement.bankAccountCode}
                  onChange={(bankAccountCode) => set({ bankAccountCode })}
                />
              </Field>
              <Field
                label={msg("ledger.journal.reference")}
                hint={msg(`${side.key}.settlementReferenceHint`)}
              >
                <Input
                  value={settlement.reference}
                  maxLength={50}
                  onChange={(e) => set({ reference: e.target.value })}
                />
              </Field>
            </div>
            {settlement.partyCode && (
              <QueryState query={unpaid}>
                {(documents) =>
                  documents.length === 0 ? (
                    <p className="text-muted text-sm">{msg(`${side.key}.nothingUnpaid`)}</p>
                  ) : (
                    <AllocationTable
                      documents={documents}
                      amount={amount}
                      value={allocations}
                      onChange={(next) => {
                        setAllocations(next);
                        setUnsaved(true);
                      }}
                      restNote={msg(`${side.key}.rest`)}
                    />
                  )
                }
              </QueryState>
            )}
            <ProblemMessage problem={problem} />
          </CardBody>
          <CardFooter>
            <Button type="submit" loading={busy} disabled={allocated(allocations) > amount}>
              {form.submitLabel(msg(`${side.key}.saveSettlement`))}
            </Button>
          </CardFooter>
        </form>
      </Card>
    </>
  );
}
