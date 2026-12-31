"use client";

import { useQuery, useQueryClient } from "@tanstack/react-query";
import { useEffect, useState } from "react";
import { useWarehouseNames } from "@/components/inventory/pickers";
import { PostingBadge } from "@/components/posting";
import { ProblemMessage } from "@/components/problem-message";
import { QueryState } from "@/components/query-state";
import {
  Button,
  Card,
  CardBody,
  CardFooter,
  type Column,
  DataTable,
  Facts,
  Field,
  Input,
  PageHeader,
  Select,
  toast,
} from "@/components/ui";
import { useSubmit } from "@/components/use-submit";
import { useCan, useScreenTab, useWorkspace } from "@/components/workspace/workspace";
import { type OnTheWay, stockApi } from "@/lib/api/inventory/stock";
import { formatDate, formatMoney, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { ArrivalLines, everything, type Typed, toRequest } from "./arrival-lines";
import { paths, refresh } from "./shared";

/** One transfer that travels: what is still to come, and the form for what has come. */
export default function ArrivalScreen() {
  const id = useScreenTab().params.id ?? "";
  const transfer = useQuery({
    queryKey: ["inv", "on-the-way", id],
    queryFn: () => stockApi.onTheWayOf(id),
  });
  return <QueryState query={transfer}>{(t) => <TransferPage transfer={t} />}</QueryState>;
}

function TransferPage({ transfer }: { transfer: OnTheWay }) {
  const { open } = useWorkspace();
  const { setTitle } = useScreenTab();
  const names = useWarehouseNames();
  const mayReceive = useCan("inv.receipts.edit");
  useEffect(() => setTitle(msg("way.of", { number: transfer.number })), [setTitle, transfer.number]);
  const name = (code: string) => names.get(code) ?? code;
  const isLeft = transfer.lines.some((l) => l.left > 0);
  const columns: Column<OnTheWay["arrivals"][number]>[] = [
    { accessorKey: "number", header: msg("ledger.col.number"), meta: { primary: true } },
    {
      accessorKey: "date",
      header: msg("ledger.journal.date"),
      cell: ({ row }) => formatDate(row.original.date),
    },
    { id: "warehouse", accessorFn: (a) => name(a.warehouseCode), header: msg("stock.warehouse") },
    {
      id: "missing",
      accessorFn: (a) => msg(a.anyMissing ? "common.yes" : "common.no"),
      header: msg("way.missing"),
    },
    {
      accessorKey: "status",
      header: msg("ledger.col.status"),
      cell: ({ row: { original: a } }) => (
        <PostingBadge
          record={{
            number: a.number,
            status: a.status,
            postedAt: a.posted ? a.date : null,
            postingError: null,
          }}
        />
      ),
    },
  ];
  return (
    <>
      <PageHeader
        title={msg("way.of", { number: transfer.number })}
        description={msg(
          isLeft
            ? "way.one.intro"
            : transfer.lines.some((l) => l.waiting > 0)
              ? "way.allWaiting"
              : "way.done",
        )}
        actions={
          <Button variant="secondary" onClick={() => open(`${paths.documents}/${transfer.transferId}`)}>
            {msg("way.transfer")}
          </Button>
        }
      />
      <div className="space-y-6">
        <Card>
          <CardBody>
            <Facts
              items={[
                { label: msg("stock.from"), value: name(transfer.warehouseCode) },
                { label: msg("stock.to"), value: name(transfer.toWarehouseCode) },
                { label: msg("way.sentOn"), value: formatDate(transfer.date) },
                { label: msg("way.value"), value: formatMoney(transfer.value) },
                { label: msg("ledger.journal.reference"), value: transfer.reference },
                { label: msg("doc.notes"), value: transfer.notes, wide: true },
              ]}
            />
          </CardBody>
        </Card>
        {isLeft && mayReceive ? (
          <ArrivalForm transfer={transfer} name={name} />
        ) : (
          <Card>
            <CardBody>
              <ArrivalLines lines={transfer.lines} />
            </CardBody>
          </Card>
        )}
        {transfer.arrivals.length > 0 && (
          <section className="space-y-3">
            <h2 className="font-semibold">{msg("way.arrivals")}</h2>
            <DataTable
              label={msg("way.arrivals")}
              columns={columns}
              rows={transfer.arrivals}
              rowId={(a) => a.id}
              searchable={false}
              onRowClick={(a) => open(`${paths.documents}/${a.id}`)}
            />
          </section>
        )}
      </div>
    </>
  );
}

function ArrivalForm({ transfer, name }: { transfer: OnTheWay; name: (code: string) => string }) {
  const [date, setDate] = useState(today);
  const [warehouseCode, setWarehouseCode] = useState(transfer.toWarehouseCode);
  const [notes, setNotes] = useState("");
  const [typed, setTyped] = useState<Typed>({});
  const { busy, problem, run } = useSubmit();
  const { open } = useWorkspace();
  const { setUnsaved } = useScreenTab();
  const queries = useQueryClient();
  const change = (next: Typed) => {
    setTyped(next);
    setUnsaved(true);
  };
  const lines = toRequest(transfer.lines, typed);
  const save = run(async () => {
    const saved = await stockApi.arrive({
      transferId: transfer.transferId,
      date,
      warehouseCode,
      notes: notes || null,
      lines,
    });
    setTyped({});
    setNotes("");
    setUnsaved(false);
    if (saved.status === "Pending") toast.success(msg("doc.sentForApproval", { number: saved.number }));
    else if (saved.postedAt) toast.success(msg("doc.saved", { number: saved.number }));
    for (const queryKey of refresh) queries.invalidateQueries({ queryKey });
    open(`${paths.documents}/${saved.id}`);
  });
  return (
    <Card>
      <form onSubmit={save}>
        <CardBody className="space-y-6">
          <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
            <Field label={msg("way.arrivedOn")} required>
              <Input type="date" value={date} min={transfer.date} onChange={(e) => setDate(e.target.value)} />
            </Field>
            <Field label={msg("way.into")} hint={msg("way.intoHint")}>
              <Select value={warehouseCode} onChange={(e) => setWarehouseCode(e.target.value)}>
                <option value={transfer.toWarehouseCode}>{name(transfer.toWarehouseCode)}</option>
                <option value={transfer.warehouseCode}>
                  {msg("way.backTo", { name: name(transfer.warehouseCode) })}
                </option>
              </Select>
            </Field>
            <Field label={msg("doc.notes")} hint={msg("way.notesHint")}>
              <Input value={notes} maxLength={500} onChange={(e) => setNotes(e.target.value)} />
            </Field>
          </div>
          <Button variant="secondary" size="sm" onClick={() => change(everything(transfer.lines))}>
            {msg("way.everything")}
          </Button>
          <ArrivalLines lines={transfer.lines} typed={typed} onChange={change} />
          <ProblemMessage problem={problem} />
        </CardBody>
        <CardFooter>
          <Button type="submit" loading={busy} disabled={lines.length === 0}>
            {msg("way.save")}
          </Button>
        </CardFooter>
      </form>
    </Card>
  );
}
