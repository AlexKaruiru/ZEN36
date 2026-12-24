"use client";

import { useQuery } from "@tanstack/react-query";
import { payables, useParties } from "@/components/ledger/trade";
import { QueryState } from "@/components/query-state";
import { Button, DataTable, EmptyState, PageHeader } from "@/components/ui";
import { useCan, useWorkspace } from "@/components/workspace/workspace";
import { purchasingApi } from "@/lib/api/procurement/purchasing";
import { msg } from "@/lib/i18n/msg";
import { invoiceColumns, paths } from "./shared";

export default function SupplierInvoicesScreen() {
  const { open } = useWorkspace();
  const canAdd = useCan("proc.invoices.match");
  const invoices = useQuery({ queryKey: ["proc", "invoices"], queryFn: () => purchasingApi.invoices() });
  const { data: suppliers = [] } = useParties(payables);
  const columns = invoiceColumns(new Map(suppliers.map((s) => [s.code, s.name])));
  return (
    <>
      <PageHeader
        title={msg("menu.proc.supplier_invoices")}
        description={msg("pi.intro")}
        actions={canAdd && <Button onClick={() => open(`${paths.invoices}/new`)}>{msg("pi.new")}</Button>}
      />
      <QueryState query={invoices}>
        {(rows) => (
          <DataTable
            label={msg("menu.proc.supplier_invoices")}
            columns={columns}
            rows={rows}
            rowId={(i) => i.id}
            onRowClick={(i) => open(`${paths.invoices}/${i.id}`)}
            empty={<EmptyState title={msg("pi.empty")} />}
          />
        )}
      </QueryState>
    </>
  );
}
