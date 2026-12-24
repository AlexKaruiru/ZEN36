"use client";

import { useQuery } from "@tanstack/react-query";
import { useState } from "react";
import { isRefused } from "@/components/posting";
import { QueryState } from "@/components/query-state";
import { Button, DataTable, EmptyState, PageHeader, Select } from "@/components/ui";
import { useCan, useWorkspace } from "@/components/workspace/workspace";
import { type Delivery, sellingApi } from "@/lib/api/sales/selling";
import { msg } from "@/lib/i18n/msg";
import { deliveryColumns, paths } from "./shared";

const views = {
  all: () => true,
  pending: (r: Delivery) => r.status === "Pending",
  refused: isRefused,
};
type View = keyof typeof views;
const columns = deliveryColumns();

export default function DeliveriesScreen() {
  const { open } = useWorkspace();
  const canAdd = useCan("sales.deliveries.edit");
  const [view, setView] = useState<View>("all");
  const deliveries = useQuery({ queryKey: ["sales", "deliveries"], queryFn: () => sellingApi.deliveries() });
  return (
    <>
      <PageHeader
        title={msg("menu.sales.deliveries")}
        description={msg("dn.intro")}
        actions={canAdd && <Button onClick={() => open(`${paths.deliveries}/new`)}>{msg("dn.new")}</Button>}
      />
      <QueryState query={deliveries}>
        {(rows) => (
          <DataTable
            label={msg("menu.sales.deliveries")}
            columns={columns}
            rows={rows.filter(views[view])}
            rowId={(r) => r.id}
            onRowClick={(r) => open(`${paths.deliveries}/${r.id}`)}
            toolbar={
              <Select
                aria-label={msg("common.show")}
                value={view}
                onChange={(e) => setView(e.target.value as View)}
              >
                {(Object.keys(views) as View[]).map((v) => (
                  <option key={v} value={v}>
                    {msg(`dn.view.${v}`)}
                  </option>
                ))}
              </Select>
            }
            empty={<EmptyState title={msg(view === "all" ? "dn.empty" : "dn.noneInView")} />}
          />
        )}
      </QueryState>
    </>
  );
}
