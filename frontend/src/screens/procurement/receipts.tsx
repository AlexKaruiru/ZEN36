"use client";

import { useQuery } from "@tanstack/react-query";
import { useState } from "react";
import { isRefused } from "@/components/posting";
import { QueryState } from "@/components/query-state";
import { Button, DataTable, EmptyState, PageHeader, Select } from "@/components/ui";
import { useCan, useWorkspace } from "@/components/workspace/workspace";
import { type GoodsReceipt, purchasingApi } from "@/lib/api/procurement/purchasing";
import { msg } from "@/lib/i18n/msg";
import { paths, receiptColumns } from "./shared";

const views = {
  all: () => true,
  pending: (r: GoodsReceipt) => r.status === "Pending",
  refused: isRefused,
};
type View = keyof typeof views;
const columns = receiptColumns();

export default function ReceiptsScreen() {
  const { open } = useWorkspace();
  const canAdd = useCan("proc.receipts.edit");
  const [view, setView] = useState<View>("all");
  const receipts = useQuery({ queryKey: ["proc", "receipts"], queryFn: () => purchasingApi.receipts() });
  return (
    <>
      <PageHeader
        title={msg("menu.proc.goods_receipts")}
        description={msg("grn.intro")}
        actions={canAdd && <Button onClick={() => open(`${paths.receipts}/new`)}>{msg("grn.new")}</Button>}
      />
      <QueryState query={receipts}>
        {(rows) => (
          <DataTable
            label={msg("menu.proc.goods_receipts")}
            columns={columns}
            rows={rows.filter(views[view])}
            rowId={(r) => r.id}
            onRowClick={(r) => open(`${paths.receipts}/${r.id}`)}
            toolbar={
              <Select
                aria-label={msg("common.show")}
                value={view}
                onChange={(e) => setView(e.target.value as View)}
              >
                {(Object.keys(views) as View[]).map((v) => (
                  <option key={v} value={v}>
                    {msg(`grn.view.${v}`)}
                  </option>
                ))}
              </Select>
            }
            empty={<EmptyState title={msg(view === "all" ? "grn.empty" : "grn.noneInView")} />}
          />
        )}
      </QueryState>
    </>
  );
}
