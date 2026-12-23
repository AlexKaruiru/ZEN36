"use client";

import { useQuery } from "@tanstack/react-query";
import { useState } from "react";
import { useBankAccounts } from "@/components/ledger/bank";
import { useAccounts } from "@/components/ledger/pickers";
import { QueryState } from "@/components/query-state";
import { Button, DataTable, EmptyState, PageHeader, Select } from "@/components/ui";
import { useCan, useWorkspace } from "@/components/workspace/workspace";
import { bankApi } from "@/lib/api/ledger/bank";
import { msg } from "@/lib/i18n/msg";
import { entryColumns } from "./shared";

export default function BankEntriesScreen() {
  const { open } = useWorkspace();
  const canAdd = useCan("fin.bank.edit");
  const [view, setView] = useState<"all" | "pending">("all");
  const entries = useQuery({ queryKey: ["ledger", "bank", "entries"], queryFn: () => bankApi.entries() });
  const { data: banks = [] } = useBankAccounts();
  const { data: accounts = [] } = useAccounts();
  return (
    <>
      <PageHeader
        title={msg("menu.fin.bank_entries")}
        description={msg("bank.entries.intro")}
        actions={
          canAdd && <Button onClick={() => open("/ledger/bank/entries/new")}>{msg("bank.newEntry")}</Button>
        }
      />
      <QueryState query={entries}>
        {(rows) => (
          <DataTable
            label={msg("menu.fin.bank_entries")}
            columns={entryColumns(banks, accounts)}
            rows={rows.filter((e) => view === "all" || e.status === "Pending")}
            rowId={(e) => e.id}
            onRowClick={(e) => open(`/ledger/bank/entries/${e.id}`)}
            toolbar={
              <Select
                aria-label={msg("common.show")}
                value={view}
                onChange={(e) => setView(e.target.value as typeof view)}
              >
                <option value="all">{msg("bank.view.all")}</option>
                <option value="pending">{msg("doc.view.pending")}</option>
              </Select>
            }
            empty={
              <EmptyState title={msg(view === "all" ? "bank.entries.empty" : "bank.entries.nonePending")} />
            }
          />
        )}
      </QueryState>
    </>
  );
}
