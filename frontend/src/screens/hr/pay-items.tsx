"use client";

import { Plus } from "lucide-react";
import { useState } from "react";
import { ActiveBadge } from "@/components/active-status";
import { QueryState } from "@/components/query-state";
import { Button, type Column, DataTable, EmptyState, PageHeader } from "@/components/ui";
import { useCan, useWorkspace } from "@/components/workspace/workspace";
import type { PayItem } from "@/lib/api/hr/payroll";
import { msg } from "@/lib/i18n/msg";
import { KenyanItemsDialog, missingKenyan } from "./kenyan-items";
import { PayItemDialog } from "./pay-item-dialog";
import { howText, paths, usePayItems } from "./shared";

const columns: Column<PayItem>[] = [
  { accessorKey: "name", header: msg("ledger.col.name"), meta: { primary: true } },
  { accessorKey: "code", header: msg("ledger.col.code") },
  { id: "kind", accessorFn: (i) => msg(`pay.kind.${i.kind}`), header: msg("pay.kind") },
  { id: "how", accessorFn: howText, header: msg("pay.how") },
  {
    id: "who",
    accessorFn: (i) => msg(i.appliesToAll ? "pay.everyone" : "pay.chosen"),
    header: msg("pay.who"),
  },
  {
    accessorKey: "isActive",
    header: msg("ledger.col.status"),
    enableGlobalFilter: false,
    cell: ({ row }) => <ActiveBadge isActive={row.original.isActive} />,
  },
];

export default function PayItemsScreen() {
  const { open } = useWorkspace();
  const canEdit = useCan("hr.pay_items.edit");
  const items = usePayItems();
  const [adding, setAdding] = useState<"one" | "kenyan" | null>(null);
  const kenyanLeft = items.data && missingKenyan(items.data).length > 0;
  return (
    <>
      <PageHeader
        title={msg("menu.hr.pay_items")}
        description={msg("pay.items.intro")}
        actions={
          canEdit && (
            <>
              {kenyanLeft && (
                <Button variant="secondary" onClick={() => setAdding("kenyan")}>
                  {msg("pay.kenya")}
                </Button>
              )}
              <Button onClick={() => setAdding("one")}>
                <Plus aria-hidden />
                {msg("pay.item.new")}
              </Button>
            </>
          )
        }
      />
      <QueryState query={items}>
        {(rows) => (
          <DataTable
            label={msg("menu.hr.pay_items")}
            columns={columns}
            rows={rows}
            rowId={(i) => i.code}
            onRowClick={(i) => open(`${paths.items}/${i.code}`)}
            searchable={rows.length > 10}
            empty={<EmptyState title={msg("pay.items.empty")} />}
          />
        )}
      </QueryState>
      {adding === "kenyan" && items.data && (
        <KenyanItemsDialog items={items.data} onClose={() => setAdding(null)} />
      )}
      {adding === "one" && (
        <PayItemDialog onClose={() => setAdding(null)} onSaved={(i) => open(`${paths.items}/${i.code}`)} />
      )}
    </>
  );
}
