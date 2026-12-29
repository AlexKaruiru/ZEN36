"use client";

import { useQuery } from "@tanstack/react-query";
import { type Side, useParties } from "@/components/ledger/trade";
import { QueryState } from "@/components/query-state";
import { DataTable, EmptyState, PageHeader, Section } from "@/components/ui";
import { useWorkspace } from "@/components/workspace/workspace";
import { msg } from "@/lib/i18n/msg";
import { CreditsTable } from "./credits-table";
import { refundColumns } from "./shared";

/** Credit that is left, with what can be done about it, and the refunds made of it. */
export function RefundsScreen({ side }: { side: Side }) {
  const { open } = useWorkspace();
  const credits = useQuery({
    queryKey: ["ledger", side.key, "credits", {}],
    queryFn: () => side.api.credits(),
  });
  const refunds = useQuery({
    queryKey: ["ledger", side.key, "refunds", {}],
    queryFn: () => side.api.refunds(),
  });
  const { data: parties = [] } = useParties(side);
  const names = new Map(parties.map((c) => [c.code, c.name]));
  return (
    <>
      <PageHeader title={msg(side.titles.refunds)} description={msg(`${side.key}.refunds.intro`)} />
      <div className="space-y-8">
        <Section title={msg(`${side.key}.credits`)}>
          <QueryState query={credits}>
            {(rows) => <CreditsTable side={side} credits={rows} names={names} />}
          </QueryState>
        </Section>
        <Section title={msg(`${side.key}.refunds`)}>
          <QueryState query={refunds}>
            {(rows) => (
              <DataTable
                label={msg(`${side.key}.refunds`)}
                columns={refundColumns(side, names)}
                rows={rows}
                rowId={(r) => r.id}
                onRowClick={(r) => open(`${side.paths.refunds}/${r.id}`)}
                empty={<EmptyState title={msg(`${side.key}.refunds.empty`)} />}
              />
            )}
          </QueryState>
        </Section>
      </div>
    </>
  );
}
