"use client";

import { useQuery } from "@tanstack/react-query";
import { type Side, useParties } from "@/components/ledger/trade";
import { QueryState } from "@/components/query-state";
import { Button, DataTable, EmptyState, PageHeader } from "@/components/ui";
import { useCan, useWorkspace } from "@/components/workspace/workspace";
import { msg } from "@/lib/i18n/msg";
import { noteColumns } from "./shared";

export function NotesScreen({ side }: { side: Side }) {
  const { open } = useWorkspace();
  const canAdd = useCan(`fin.${side.key}.edit`);
  const notes = useQuery({
    queryKey: ["ledger", side.key, "notes", {}],
    queryFn: () => side.api.notes(),
  });
  const { data: parties = [] } = useParties(side);
  const names = new Map(parties.map((c) => [c.code, c.name]));
  return (
    <>
      <PageHeader
        title={msg(side.titles.notes)}
        description={msg(`${side.key}.notes.intro`)}
        actions={
          canAdd && (
            <Button onClick={() => open(`${side.paths.notes}/new`)}>{msg(`${side.key}.newNote`)}</Button>
          )
        }
      />
      <QueryState query={notes}>
        {(rows) => (
          <DataTable
            label={msg(side.titles.notes)}
            columns={noteColumns(side, names)}
            rows={rows}
            rowId={(n) => n.id}
            onRowClick={(n) => open(`${side.paths.notes}/${n.id}`)}
            empty={<EmptyState title={msg(`${side.key}.notes.empty`)} />}
          />
        )}
      </QueryState>
    </>
  );
}
