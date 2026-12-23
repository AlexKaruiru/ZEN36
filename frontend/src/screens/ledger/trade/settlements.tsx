"use client";

import { useQuery } from "@tanstack/react-query";
import { type Side, useParties } from "@/components/ledger/trade";
import { QueryState } from "@/components/query-state";
import { Button, DataTable, EmptyState, PageHeader } from "@/components/ui";
import { useCan, useWorkspace } from "@/components/workspace/workspace";
import { msg } from "@/lib/i18n/msg";
import { settlementColumns } from "./shared";

export function SettlementsScreen({ side }: { side: Side }) {
  const { open } = useWorkspace();
  const canAdd = useCan(`fin.${side.key}.edit`);
  const settlements = useQuery({
    queryKey: ["ledger", side.key, "settlements", {}],
    queryFn: () => side.api.settlements(),
  });
  const { data: parties = [] } = useParties(side);
  const names = new Map(parties.map((c) => [c.code, c.name]));
  return (
    <>
      <PageHeader
        title={msg(side.titles.settlements)}
        description={msg(`${side.key}.settlements.intro`)}
        actions={
          canAdd && (
            <Button onClick={() => open(`${side.paths.settlements}/new`)}>
              {msg(`${side.key}.newSettlement`)}
            </Button>
          )
        }
      />
      <QueryState query={settlements}>
        {(rows) => (
          <DataTable
            label={msg(side.titles.settlements)}
            columns={settlementColumns(side, names)}
            rows={rows}
            rowId={(r) => r.id}
            onRowClick={(r) => open(`${side.paths.settlements}/${r.id}`)}
            empty={<EmptyState title={msg(`${side.key}.settlements.empty`)} />}
          />
        )}
      </QueryState>
    </>
  );
}
