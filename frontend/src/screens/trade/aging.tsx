"use client";

import { keepPreviousData, useQuery } from "@tanstack/react-query";
import { useState } from "react";
import { AgingTable } from "@/components/ledger/aging-table";
import type { Side } from "@/components/ledger/trade";
import { QueryState } from "@/components/query-state";
import { Field, Input, PageHeader } from "@/components/ui";
import { useWorkspace } from "@/components/workspace/workspace";
import { today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";

export function AgingScreen({ side }: { side: Side }) {
  const { open } = useWorkspace();
  const [asOf, setAsOf] = useState(() => today());
  const aging = useQuery({
    queryKey: ["ledger", side.key, "aging", asOf],
    queryFn: () => side.api.aging(asOf),
    placeholderData: keepPreviousData,
  });
  return (
    <>
      <PageHeader
        title={msg(side.titles.aging)}
        description={msg(`${side.key}.aging.intro`)}
        actions={
          <Field label={msg("aging.asOf")}>
            <Input type="date" value={asOf} onChange={(e) => setAsOf(e.target.value || today())} />
          </Field>
        }
      />
      <QueryState query={aging}>
        {(rows) => (
          <AgingTable
            label={msg(side.titles.aging)}
            party={msg(`${side.key}.party`)}
            rows={rows}
            onOpen={(code) => open(`${side.paths.parties}/${code}`)}
          />
        )}
      </QueryState>
    </>
  );
}
