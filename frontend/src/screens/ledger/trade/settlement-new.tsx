"use client";

import { useQuery, useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { type Allocations, AllocationTable, allocated } from "@/components/ledger/allocations";
import { AccountSelect } from "@/components/ledger/pickers";
import { PartySelect, type Side, useParties } from "@/components/ledger/trade";
import { ProblemMessage } from "@/components/problem-message";
import { QueryState } from "@/components/query-state";
import {
  AmountInput,
  Button,
  Card,
  CardBody,
  CardFooter,
  Field,
  Input,
  PageHeader,
  toast,
} from "@/components/ui";
import { useSubmit } from "@/components/use-submit";
import { useScreenTab, useWorkspace } from "@/components/workspace/workspace";
import { parseAmount, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";

const blank = () => ({
  partyCode: "",
  date: today(),
  amount: "",
  bankAccountCode: "",
  reference: "",
});

export function NewSettlementScreen({ side }: { side: Side }) {
  const [settlement, setSettlement] = useState(blank);
  const [allocations, setAllocations] = useState<Allocations>({});
  const { busy, problem, run } = useSubmit();
  const { setUnsaved } = useScreenTab();
  const { open } = useWorkspace();
  const queries = useQueryClient();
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
    const saved = await side.api.createSettlement({
      partyCode: settlement.partyCode,
      date: settlement.date,
      amount,
      bankAccountCode: settlement.bankAccountCode,
      reference: settlement.reference || null,
      allocations: Object.entries(allocations)
        .map(([documentId, text]) => ({ documentId, amount: parseAmount(text) }))
        .filter((a) => a.amount > 0),
    });
    const done = saved.status === "Pending" ? "doc.sentForApproval" : "doc.saved";
    toast.success(msg(done, { number: saved.number }));
    setSettlement(blank());
    setAllocations({});
    setUnsaved(false);
    queries.invalidateQueries({ queryKey: ["ledger"] });
    queries.setQueryData(["ledger", side.key, "settlement", saved.id], saved); // its tab shows it at once
    open(`${side.paths.settlements}/${saved.id}`);
  });

  return (
    <>
      <PageHeader
        title={msg(`${side.key}.newSettlement`)}
        description={msg(`${side.key}.newSettlement.intro`)}
      />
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
              {msg(`${side.key}.saveSettlement`)}
            </Button>
          </CardFooter>
        </form>
      </Card>
    </>
  );
}
