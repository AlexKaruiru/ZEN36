"use client";

import { keepPreviousData, useInfiniteQuery } from "@tanstack/react-query";
import { useState } from "react";
import { AccountSelect } from "@/components/ledger/pickers";
import { QueryState } from "@/components/query-state";
import {
  Button,
  type Column,
  DataTable,
  DateRange,
  EmptyState,
  PageHeader,
  SearchInput,
  StatusBadge,
} from "@/components/ui";
import { useCan, useWorkspace } from "@/components/workspace/workspace";
import { clientApi, type JournalFilter } from "@/lib/api/client";
import type { JournalSummary } from "@/lib/api/types";
import { formatDate, formatMoney } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { moduleName } from "@/lib/screens";

const columns: Column<JournalSummary>[] = [
  { accessorKey: "number", header: msg("ledger.col.number"), meta: { primary: true } },
  {
    accessorKey: "entryDate",
    header: msg("ledger.journal.date"),
    cell: ({ row }) => formatDate(row.original.entryDate),
  },
  { accessorKey: "description", header: msg("ledger.journal.description") },
  { accessorKey: "reference", header: msg("ledger.journal.reference") },
  {
    accessorKey: "sourceModule",
    header: msg("ledger.col.from"),
    cell: ({ row }) => moduleName(row.original.sourceModule),
  },
  {
    accessorKey: "total",
    header: msg("ledger.col.total"),
    meta: { numeric: true },
    cell: ({ row }) => formatMoney(row.original.total),
  },
  {
    accessorKey: "status",
    header: msg("ledger.col.status"),
    cell: ({ row }) => <StatusBadge status={row.original.status} />,
  },
];

const everything: JournalFilter = { from: "", to: "", accountId: "", search: "" };

export default function JournalsScreen() {
  const { open } = useWorkspace();
  const canPost = useCan("fin.journals.post");
  const [filter, setFilter] = useState(everything);
  const filtered = Object.values(filter).some(Boolean);
  const journals = useInfiniteQuery({
    queryKey: ["ledger", "journals", filter],
    queryFn: ({ pageParam }) => clientApi.journals(filter, pageParam),
    initialPageParam: undefined as number | undefined,
    getNextPageParam: (last) => (last.length === clientApi.pageSize ? last.at(-1)?.number : undefined),
    placeholderData: keepPreviousData,
  });

  return (
    <>
      <PageHeader
        title={msg("menu.fin.journal_list")}
        description={msg("ledger.journals.intro")}
        actions={
          canPost && <Button onClick={() => open("/ledger/journals/new")}>{msg("menu.fin.journals")}</Button>
        }
      />
      <QueryState query={journals}>
        {({ pages }) => (
          <DataTable
            label={msg("menu.fin.journal_list")}
            columns={columns}
            rows={pages.flat()}
            rowId={(j) => j.id}
            onRowClick={(j) => open(`/ledger/journals/${j.id}`)}
            fromServer={{
              more: journals.hasNextPage,
              loading: journals.isFetching,
              loadMore: () => journals.fetchNextPage(),
            }}
            toolbar={
              <>
                <SearchInput
                  label={msg("menu.fin.journal_list")}
                  placeholder={msg("ledger.journals.search")}
                  value={filter.search}
                  onChange={(search) => setFilter((f) => ({ ...f, search }))}
                  delay={300}
                  className="max-sm:w-full"
                />
                <DateRange value={filter} onChange={(dates) => setFilter((f) => ({ ...f, ...dates }))} />
                <div className="w-full sm:w-60">
                  <AccountSelect
                    aria-label={msg("ledger.col.account")}
                    placeholder={msg("ledger.journals.anyAccount")}
                    includeInactive
                    value={filter.accountId}
                    onChange={(accountId) => setFilter((f) => ({ ...f, accountId }))}
                  />
                </div>
                {filtered && (
                  <Button variant="ghost" onClick={() => setFilter(everything)}>
                    {msg("common.clearFilters")}
                  </Button>
                )}
              </>
            }
            empty={<EmptyState title={msg(filtered ? "ledger.journals.noMatch" : "ledger.journals.empty")} />}
          />
        )}
      </QueryState>
    </>
  );
}
