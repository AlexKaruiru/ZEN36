"use client";

import { useQuery } from "@tanstack/react-query";
import { receivables, useParties } from "@/components/ledger/trade";
import { QueryState } from "@/components/query-state";
import { Button, DataTable, EmptyState, PageHeader } from "@/components/ui";
import { useCan, useWorkspace } from "@/components/workspace/workspace";
import { sellingApi } from "@/lib/api/sales/selling";
import { msg } from "@/lib/i18n/msg";
import { invoiceColumns, paths } from "./shared";

export default function SalesInvoicesScreen() {
  const { open } = useWorkspace();
  const canAdd = useCan("sales.invoices.create");
  const invoices = useQuery({ queryKey: ["sales", "invoices"], queryFn: () => sellingApi.invoices() });
  const { data: customers = [] } = useParties(receivables);
  const columns = invoiceColumns(new Map(customers.map((s) => [s.code, s.name])));
  return (
    <>
      <PageHeader
        title={msg("menu.sales.sales_invoices")}
        description={msg("si.intro")}
        actions={canAdd && <Button onClick={() => open(`${paths.invoices}/new`)}>{msg("si.new")}</Button>}
      />
      <QueryState query={invoices}>
        {(rows) => (
          <DataTable
            label={msg("menu.sales.sales_invoices")}
            columns={columns}
            rows={rows}
            rowId={(i) => i.id}
            onRowClick={(i) => open(`${paths.invoices}/${i.id}`)}
            empty={<EmptyState title={msg("si.empty")} />}
          />
        )}
      </QueryState>
    </>
  );
}
