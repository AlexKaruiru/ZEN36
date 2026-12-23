"use client";

import { useQuery } from "@tanstack/react-query";
import { useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { QueryState } from "@/components/query-state";
import {
  Button,
  type Column,
  DataTable,
  EmptyState,
  Field,
  Input,
  PageHeader,
  StatusBadge,
  toast,
} from "@/components/ui";
import { useCan } from "@/components/workspace/workspace";
import { clientApi } from "@/lib/api/client";
import type { FiscalPeriod } from "@/lib/api/types";
import { addDays, endOfMonth, formatDate, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";

/** The month after the last period, or this month for the first one. */
export function nextPeriod(periods: FiscalPeriod[], now = today()) {
  const last = periods
    .map((p) => p.endDate)
    .sort()
    .at(-1);
  const startDate = last ? addDays(last, 1) : `${now.slice(0, 7)}-01`;
  return { code: startDate.slice(0, 7), startDate, endDate: endOfMonth(startDate) };
}

export default function PeriodsScreen() {
  const periods = useQuery({ queryKey: ["ledger", "periods"], queryFn: clientApi.periods });
  const canAdd = useCan("fin.setup.edit");
  const canClose = useCan("fin.periods.close");
  const [adding, setAdding] = useState(false);
  const [changing, setChanging] = useState<FiscalPeriod | null>(null);
  const closing = changing?.status === "Open";

  const columns: Column<FiscalPeriod>[] = [
    { accessorKey: "code", header: msg("ledger.col.period"), meta: { primary: true } },
    {
      accessorKey: "startDate",
      header: msg("common.from"),
      cell: ({ row }) => formatDate(row.original.startDate),
    },
    { accessorKey: "endDate", header: msg("common.to"), cell: ({ row }) => formatDate(row.original.endDate) },
    {
      accessorKey: "status",
      header: msg("ledger.col.status"),
      cell: ({ row }) => <StatusBadge status={row.original.status} />,
    },
  ];
  if (canClose) {
    columns.push({
      id: "action",
      header: msg("common.action"),
      enableSorting: false,
      cell: ({ row: { original } }) => (
        <Button
          variant="secondary"
          size="sm"
          aria-label={msg(original.status === "Open" ? "ledger.period.closeOne" : "ledger.period.reopenOne", {
            code: original.code,
          })}
          onClick={() => setChanging(original)}
        >
          {msg(original.status === "Open" ? "ledger.period.close" : "ledger.period.reopen")}
        </Button>
      ),
    });
  }

  const add = <Button onClick={() => setAdding(true)}>{msg("ledger.period.add")}</Button>;
  return (
    <>
      <PageHeader
        title={msg("menu.fin.periods")}
        description={msg("ledger.periods.intro")}
        actions={canAdd && periods.data && add}
      />
      <QueryState query={periods}>
        {(rows) => (
          <>
            <DataTable
              label={msg("menu.fin.periods")}
              columns={columns}
              rows={rows.toReversed()}
              rowId={(p) => p.id}
              searchable={rows.length > 12}
              empty={
                <EmptyState
                  title={msg("ledger.periods.empty")}
                  description={msg("ledger.periods.emptyBody")}
                />
              }
            />
            {adding && <NewPeriod periods={rows} onClose={() => setAdding(false)} />}
          </>
        )}
      </QueryState>
      {changing && (
        <ActionDialog
          open
          onClose={() => setChanging(null)}
          title={msg(closing ? "ledger.period.closeOne" : "ledger.period.reopenOne", { code: changing.code })}
          description={msg(closing ? "ledger.period.closeBody" : "ledger.period.reopenBody")}
          submitLabel={msg(closing ? "ledger.period.close" : "ledger.period.reopen")}
          action={() => (closing ? clientApi.closePeriod(changing.id) : clientApi.reopenPeriod(changing.id))}
          refresh={[["ledger", "periods"]]}
          onDone={(p) =>
            toast.success(msg(closing ? "ledger.period.closed" : "ledger.period.reopened", { code: p.code }))
          }
        />
      )}
    </>
  );
}

function NewPeriod({ periods, onClose }: { periods: FiscalPeriod[]; onClose: () => void }) {
  const [period, setPeriod] = useState(() => nextPeriod(periods));
  const set = (patch: Partial<typeof period>) => setPeriod((p) => ({ ...p, ...patch }));
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("ledger.period.add")}
      submitLabel={msg("ledger.period.create")}
      action={() => clientApi.createPeriod({ ...period, code: period.code.trim() })}
      refresh={[["ledger", "periods"]]}
      onDone={(p) => toast.success(msg("ledger.period.created", { code: p.code }))}
    >
      <Field label={msg("ledger.col.period")} required>
        <Input value={period.code} maxLength={20} onChange={(e) => set({ code: e.target.value })} />
      </Field>
      <div className="grid gap-4 sm:grid-cols-2">
        <Field label={msg("ledger.period.firstDay")} required>
          <Input type="date" value={period.startDate} onChange={(e) => set({ startDate: e.target.value })} />
        </Field>
        <Field label={msg("ledger.period.lastDay")} required>
          <Input
            type="date"
            value={period.endDate}
            min={period.startDate}
            onChange={(e) => set({ endDate: e.target.value })}
          />
        </Field>
      </div>
    </ActionDialog>
  );
}
