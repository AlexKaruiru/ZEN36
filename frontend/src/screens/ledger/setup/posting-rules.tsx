"use client";

import { useQuery } from "@tanstack/react-query";
import { QueryState } from "@/components/query-state";
import { Button, type Column, DataTable, EmptyState, PageHeader, StatusBadge } from "@/components/ui";
import { useCan, useWorkspace } from "@/components/workspace/workspace";
import { type PostingRule, setupApi } from "@/lib/api/ledger/finance";
import { msg } from "@/lib/i18n/msg";

const columns: Column<PostingRule>[] = [
  { accessorKey: "code", header: msg("ledger.col.code"), meta: { primary: true } },
  { accessorKey: "description", header: msg("ledger.journal.description") },
  {
    id: "accounts",
    accessorFn: (r) => [...new Set(r.lines.map((l) => l.accountCode))].join(", "),
    header: msg("rule.accounts"),
  },
  {
    accessorKey: "status",
    header: msg("ledger.col.status"),
    cell: ({ row }) => <StatusBadge status={row.original.status} />,
  },
];

export default function PostingRulesScreen() {
  const { open } = useWorkspace();
  const canEdit = useCan("fin.setup.edit");
  const rules = useQuery({ queryKey: ["ledger", "posting-rules"], queryFn: setupApi.rules });
  return (
    <>
      <PageHeader
        title={msg("menu.fin.setup_posting_rules")}
        description={msg("rule.intro")}
        actions={
          canEdit && (
            <Button onClick={() => open("/ledger/setup/posting-rules/new")}>{msg("rule.new")}</Button>
          )
        }
      />
      <QueryState query={rules}>
        {(rows) => (
          <DataTable
            label={msg("menu.fin.setup_posting_rules")}
            columns={columns}
            rows={rows}
            rowId={(r) => r.id}
            onRowClick={(r) => open(`/ledger/setup/posting-rules/${r.code}`)}
            empty={<EmptyState title={msg("rule.empty")} />}
          />
        )}
      </QueryState>
    </>
  );
}
