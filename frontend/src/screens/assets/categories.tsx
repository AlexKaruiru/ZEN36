"use client";

import { Plus } from "lucide-react";
import { useState } from "react";
import { ActiveBadge, SetActiveDialog } from "@/components/active-status";
import { QueryState } from "@/components/query-state";
import { Button, type Column, DataTable, EmptyState, PageHeader } from "@/components/ui";
import { useCan } from "@/components/workspace/workspace";
import { type AssetCategory, assetsApi } from "@/lib/api/fa/assets";
import { msg } from "@/lib/i18n/msg";
import { CategoryDialog } from "./category-dialog";
import { methodText, useAccountLabel, useCategories } from "./shared";

export default function AssetCategoriesScreen() {
  const categories = useCategories();
  const canEdit = useCan("fa.categories.edit");
  const account = useAccountLabel();
  const [editing, setEditing] = useState<"new" | AssetCategory | null>(null);
  const [switching, setSwitching] = useState<AssetCategory | null>(null);
  const columns: Column<AssetCategory>[] = [
    { accessorKey: "name", header: msg("ledger.col.name"), meta: { primary: true } },
    { accessorKey: "code", header: msg("ledger.col.code") },
    { id: "method", accessorFn: methodText, header: msg("asset.method") },
    { id: "account", accessorFn: (c) => account(c.assetAccountCode), header: msg("asset.costAccount") },
    {
      accessorKey: "isActive",
      header: msg("ledger.col.status"),
      enableGlobalFilter: false,
      cell: ({ row }) => <ActiveBadge isActive={row.original.isActive} />,
    },
  ];
  if (canEdit) {
    columns.push({
      id: "action",
      header: msg("common.action"),
      enableSorting: false,
      cell: ({ row: { original: c } }) => (
        <span className="flex gap-2">
          <Button variant="secondary" size="sm" onClick={() => setEditing(c)}>
            {msg("common.edit")}
            <span className="sr-only"> {c.name}</span>
          </Button>
          <Button variant="secondary" size="sm" onClick={() => setSwitching(c)}>
            {msg(c.isActive ? "common.deactivate" : "common.activate")}
            <span className="sr-only"> {c.name}</span>
          </Button>
        </span>
      ),
    });
  }
  return (
    <>
      <PageHeader
        title={msg("menu.fa.categories")}
        description={msg("asset.categories.intro")}
        actions={
          canEdit && (
            <Button onClick={() => setEditing("new")}>
              <Plus aria-hidden />
              {msg("asset.category.new")}
            </Button>
          )
        }
      />
      <QueryState query={categories}>
        {(rows) => (
          <DataTable
            label={msg("menu.fa.categories")}
            columns={columns}
            rows={rows}
            rowId={(c) => c.code}
            searchable={rows.length > 10}
            empty={<EmptyState title={msg("asset.categories.empty")} />}
          />
        )}
      </QueryState>
      {editing && (
        <CategoryDialog category={editing === "new" ? undefined : editing} onClose={() => setEditing(null)} />
      )}
      {switching && (
        <SetActiveDialog
          record={switching}
          effect={msg(switching.isActive ? "asset.category.deactivateBody" : "asset.category.activateBody")}
          action={(isActive) => assetsApi.setCategoryActive(switching.code, isActive)}
          refresh={[["fa"]]}
          onClose={() => setSwitching(null)}
        />
      )}
    </>
  );
}
