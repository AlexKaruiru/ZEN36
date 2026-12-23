"use client";

import { useQuery } from "@tanstack/react-query";
import { useState } from "react";
import { type Side, useParties } from "@/components/ledger/trade";
import { QueryState } from "@/components/query-state";
import { Button, DataTable, EmptyState, PageHeader, Select } from "@/components/ui";
import { useCan, useWorkspace } from "@/components/workspace/workspace";
import type { TradeDocument } from "@/lib/api/ledger/trade";
import { msg } from "@/lib/i18n/msg";
import { documentColumns, payState } from "./shared";

const views = {
  all: () => true,
  pending: (i: TradeDocument) => i.status === "Pending",
  open: (i: TradeDocument) => i.outstanding > 0,
  overdue: (i: TradeDocument) => payState(i) === "overdue",
};
type View = keyof typeof views;

export function DocumentsScreen({ side }: { side: Side }) {
  const { open } = useWorkspace();
  const canAdd = useCan(`fin.${side.key}.edit`);
  const [view, setView] = useState<View>("all");
  // The backend sends the newest 1000: ask it for the unpaid ones, or old ones would be missing.
  const openOnly = view === "open" || view === "overdue";
  const documents = useQuery({
    queryKey: ["ledger", side.key, "documents", { openOnly }],
    queryFn: () => side.api.documents({ openOnly }),
  });
  const { data: parties = [] } = useParties(side);
  const names = new Map(parties.map((c) => [c.code, c.name]));
  return (
    <>
      <PageHeader
        title={msg(side.titles.documents)}
        description={msg(`${side.key}.documents.intro`)}
        actions={
          canAdd && (
            <Button onClick={() => open(`${side.paths.documents}/new`)}>
              {msg(`${side.key}.newDocument`)}
            </Button>
          )
        }
      />
      <QueryState query={documents}>
        {(rows) => (
          <DataTable
            label={msg(side.titles.documents)}
            columns={documentColumns(side, names)}
            rows={rows.filter(views[view])}
            rowId={(i) => i.id}
            onRowClick={(i) => open(`${side.paths.documents}/${i.id}`)}
            toolbar={
              <Select
                aria-label={msg("common.show")}
                value={view}
                onChange={(e) => setView(e.target.value as View)}
              >
                {(Object.keys(views) as View[]).map((v) => (
                  <option key={v} value={v}>
                    {msg(v === "all" ? `${side.key}.view.all` : `doc.view.${v}`)}
                  </option>
                ))}
              </Select>
            }
            empty={
              <EmptyState title={msg(`${side.key}.documents.${view === "all" ? "empty" : "noneInView"}`)} />
            }
          />
        )}
      </QueryState>
    </>
  );
}
