"use client";

import { useQuery } from "@tanstack/react-query";
import { Plus } from "lucide-react";
import { type FormEvent, useState } from "react";
import { QueryState } from "@/components/query-state";
import {
  Button,
  type Column,
  DataTable,
  Dialog,
  EmptyState,
  Field,
  MonthInput,
  PageHeader,
  Select,
  YearSelect,
} from "@/components/ui";
import { useCan, useWorkspace } from "@/components/workspace/workspace";
import { type TaxReturn, taxApi } from "@/lib/api/tax/tax";
import { formatDate, formatMoney, formatMonth, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { lastMonth } from "./obligations";
import { FilingBadge, keyOf, monthOf, paths, useObligations } from "./shared";

const columns: Column<TaxReturn>[] = [
  { accessorKey: "name", header: msg("filing.tax"), meta: { primary: true } },
  {
    accessorKey: "period",
    header: msg("filing.for"),
    cell: ({ row }) => formatMonth(monthOf(row.original.period)),
  },
  {
    accessorKey: "payable",
    header: msg("filing.toPay"),
    enableGlobalFilter: false,
    meta: { numeric: true },
    cell: ({ row }) => formatMoney(row.original.payable),
  },
  { accessorKey: "acknowledgementNo", header: msg("filing.acknowledgement") },
  {
    accessorKey: "paidOn",
    header: msg("filing.paidOn"),
    cell: ({ row }) => row.original.paidOn && formatDate(row.original.paidOn),
  },
  {
    accessorKey: "status",
    header: msg("ledger.col.status"),
    cell: ({ row }) => <FilingBadge status={row.original.status} />,
  },
];

export default function TaxReturnsScreen() {
  const { open } = useWorkspace();
  const canPrepare = useCan("tax.returns.prepare");
  const [year, setYear] = useState(Number(today().slice(0, 4)));
  const [choosing, setChoosing] = useState(false);
  const returns = useQuery({ queryKey: ["tax", "returns", year], queryFn: () => taxApi.returns(year) });
  return (
    <>
      <PageHeader
        title={msg("menu.tax.returns")}
        description={msg("filing.returns.intro")}
        actions={
          canPrepare && (
            <Button onClick={() => setChoosing(true)}>
              <Plus aria-hidden />
              {msg("filing.return.new")}
            </Button>
          )
        }
      />
      <QueryState query={returns}>
        {(all) => (
          <DataTable
            label={msg("menu.tax.returns")}
            columns={columns}
            rows={all}
            rowId={(r) => `${r.obligationCode} ${r.period}`}
            onRowClick={(r) => open(paths.return(keyOf(r)))}
            toolbar={<YearSelect value={year} onChange={setYear} />}
            empty={<EmptyState title={msg("filing.returns.empty", { year })} />}
          />
        )}
      </QueryState>
      {choosing && <ChooseReturn onClose={() => setChoosing(false)} />}
    </>
  );
}

/** Which tax and month; the return's own page does the rest. */
function ChooseReturn({ onClose }: { onClose: () => void }) {
  const { open } = useWorkspace();
  const { data } = useObligations();
  const active = data?.filter((o) => o.isActive) ?? [];
  const [chosen, setCode] = useState("");
  const code = chosen || (active[0]?.code ?? "");
  const [month, setMonth] = useState(lastMonth);
  const go = (event: FormEvent) => {
    event.preventDefault();
    onClose();
    open(paths.return(keyOf({ obligationCode: code, period: month.slice(0, 7) })));
  };
  return (
    <Dialog open onOpenChange={(next) => !next && onClose()} title={msg("filing.return.new")}>
      <form onSubmit={go} data-unsaved-ignore className="space-y-4 pb-3">
        <Field
          label={msg("filing.tax")}
          required
          hint={data && active.length === 0 && msg("filing.obligations.empty")}
        >
          <Select value={code} onChange={(e) => setCode(e.target.value)}>
            {active.map((o) => (
              <option key={o.code} value={o.code}>
                {o.name}
              </option>
            ))}
          </Select>
        </Field>
        <Field label={msg("month.pick")} required>
          <MonthInput value={month} onChange={setMonth} />
        </Field>
        <div className="flex justify-end">
          <Button type="submit" disabled={!code || !month}>
            {msg("filing.return.go")}
          </Button>
        </div>
      </form>
    </Dialog>
  );
}
