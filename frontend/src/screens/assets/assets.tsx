"use client";

import { Plus } from "lucide-react";
import { useState } from "react";
import { views as waiting } from "@/components/journal-records";
import { QueryState } from "@/components/query-state";
import {
  Button,
  Card,
  CardBody,
  type Column,
  DataTable,
  EmptyState,
  Facts,
  PageHeader,
  Select,
} from "@/components/ui";
import { useCan, useWorkspace } from "@/components/workspace/workspace";
import type { Asset } from "@/lib/api/fa/assets";
import { formatMoney } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { AssetBadge, inUse, paths, useAssets, useCategories } from "./shared";

const views = {
  current: (a: Asset) => a.disposedOn === null && a.status !== "Rejected",
  pending: waiting.pending,
  refused: waiting.refused,
  disposed: (a: Asset) => a.disposedOn !== null,
  all: waiting.all,
};
type View = keyof typeof views;

const amount = (key: "cost" | "netBookValue", header: string): Column<Asset> => ({
  accessorKey: key,
  header,
  enableGlobalFilter: false,
  meta: { numeric: true },
  cell: ({ row }) => formatMoney(row.original[key]),
});

export default function AssetsScreen() {
  const { open } = useWorkspace();
  const canAdd = useCan("fa.assets.edit");
  const [view, setView] = useState<View>("current");
  const [category, setCategory] = useState("");
  const assets = useAssets();
  const { data: categories = [] } = useCategories();
  const columns: Column<Asset>[] = [
    { accessorKey: "name", header: msg("ledger.col.name"), meta: { primary: true } },
    { accessorKey: "number", header: msg("ledger.col.number") },
    {
      id: "category",
      accessorFn: (a) => categories.find((c) => c.code === a.categoryCode)?.name ?? a.categoryCode,
      header: msg("asset.category"),
    },
    { accessorKey: "location", header: msg("asset.location") },
    amount("cost", msg("asset.cost")),
    amount("netBookValue", msg("asset.bookValue")),
    {
      accessorKey: "status",
      header: msg("ledger.col.status"),
      enableGlobalFilter: false,
      cell: ({ row }) => <AssetBadge asset={row.original} />,
    },
  ];
  return (
    <>
      <PageHeader
        title={msg("menu.fa.assets")}
        description={msg("asset.intro")}
        actions={
          canAdd && (
            <Button onClick={() => open(`${paths.assets}/new`)}>
              <Plus aria-hidden />
              {msg("asset.new")}
            </Button>
          )
        }
      />
      <QueryState query={assets}>
        {(all) => {
          const inCategory = all.filter((a) => !category || a.categoryCode === category);
          const used = inCategory.filter(inUse);
          const total = (of: (a: Asset) => number) => formatMoney(used.reduce((sum, a) => sum + of(a), 0));
          return (
            <div className="space-y-6">
              <Card>
                <CardBody>
                  <Facts
                    items={[
                      { label: msg("asset.countInUse"), value: String(used.length) },
                      { label: msg("asset.cost"), value: total((a) => a.cost) },
                      { label: msg("asset.accumulated"), value: total((a) => a.accumulatedDepreciation) },
                      { label: msg("asset.bookValue"), value: total((a) => a.netBookValue) },
                    ]}
                  />
                </CardBody>
              </Card>
              <DataTable
                label={msg("menu.fa.assets")}
                columns={columns}
                rows={inCategory.filter(views[view])}
                rowId={(a) => a.id}
                onRowClick={(a) => open(`${paths.assets}/${a.id}`)}
                toolbar={
                  <>
                    <Select
                      aria-label={msg("asset.category")}
                      value={category}
                      onChange={(e) => setCategory(e.target.value)}
                    >
                      <option value="">{msg("asset.allCategories")}</option>
                      {categories.map((c) => (
                        <option key={c.code} value={c.code}>
                          {c.name}
                        </option>
                      ))}
                    </Select>
                    <Select
                      aria-label={msg("common.show")}
                      value={view}
                      onChange={(e) => setView(e.target.value as View)}
                    >
                      {(Object.keys(views) as View[]).map((v) => (
                        <option key={v} value={v}>
                          {msg(`records.view.${v}`)}
                        </option>
                      ))}
                    </Select>
                  </>
                }
                empty={<EmptyState title={msg(all.length ? "records.noneInView" : "asset.empty")} />}
              />
            </div>
          );
        }}
      </QueryState>
    </>
  );
}
