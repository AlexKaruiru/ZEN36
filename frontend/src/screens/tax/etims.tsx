"use client";

import { useQuery } from "@tanstack/react-query";
import { useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { QueryState } from "@/components/query-state";
import {
  Alert,
  Badge,
  Button,
  type Column,
  DataTable,
  DateRange,
  EmptyState,
  PageHeader,
  Select,
  type Tone,
  toast,
} from "@/components/ui";
import { useCan } from "@/components/workspace/workspace";
import { type EtimsDocument, taxApi } from "@/lib/api/tax/tax";
import { formatDate, formatDateTime, formatMoney, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { refresh } from "./shared";

type Status = EtimsDocument["status"];
const statuses: Status[] = ["Pending", "Failed", "Sent"];
const tones: Record<Status, Tone> = { Pending: "warning", Failed: "danger", Sent: "success" };

const amount = (key: "net" | "tax", header: string): Column<EtimsDocument> => ({
  accessorKey: key,
  header,
  enableGlobalFilter: false,
  meta: { numeric: true },
  cell: ({ row }) => formatMoney(row.original[key]),
});

const columns: Column<EtimsDocument>[] = [
  { accessorKey: "documentNumber", header: msg("filing.invoice"), meta: { primary: true } },
  {
    accessorKey: "date",
    header: msg("ledger.journal.date"),
    cell: ({ row }) => <span className="whitespace-nowrap">{formatDate(row.original.date)}</span>,
  },
  { accessorKey: "customerName", header: msg("prj.customer") },
  { accessorKey: "customerPin", header: msg("filing.pin") },
  amount("net", msg("filing.vat.value")),
  amount("tax", msg("filing.vat.vat")),
  {
    accessorKey: "controlNumber",
    header: msg("filing.controlNumber"),
    cell: ({ row: { original: d } }) => (
      <span title={d.sentAt ? formatDateTime(d.sentAt) : undefined}>{d.controlNumber}</span>
    ),
  },
  {
    accessorKey: "status",
    header: msg("ledger.col.status"),
    cell: ({ row: { original: d } }) => (
      <>
        <Badge tone={tones[d.status]}>{msg(`filing.etims.${d.status}`)}</Badge>
        {d.status === "Failed" && <span className="block text-danger text-xs">{d.lastError}</span>}
      </>
    ),
  },
];

/** Sales invoices on their way to the tax authority's e-invoicing. */
export default function EtimsScreen() {
  const canSend = useCan("tax.etims.send");
  const [range, setRange] = useState({ from: `${today().slice(0, 7)}-01`, to: today() });
  const [status, setStatus] = useState<Status | "">("");
  const [doing, setDoing] = useState<"queue" | "send" | "retry" | null>(null);
  const setup = useQuery({ queryKey: ["tax", "etims-setup"], queryFn: taxApi.etimsSetup });
  const documents = useQuery({
    queryKey: ["tax", "etims", range],
    queryFn: () => taxApi.etims(range),
    enabled: range.from !== "" && range.to !== "",
    placeholderData: (before) => before, // no jumping while the dates change
  });
  const limit = setup.data?.maxAttempts ?? Number.POSITIVE_INFINITY;
  const waiting = documents.data?.filter((d) => d.status !== "Sent" && d.attempts < limit) ?? [];
  const stuck = documents.data?.filter((d) => d.status !== "Sent" && d.attempts >= limit) ?? [];
  const actions = {
    queue: async () => {
      const done = await taxApi.queueEtims(range);
      toast.success(msg("filing.etims.queued", { count: done.queued }));
    },
    send: async () => {
      const done = await taxApi.sendEtims();
      if (done.failed) toast.error(msg("filing.etims.sendFailed", { sent: done.sent, failed: done.failed }));
      else toast.success(msg("filing.etims.sendDone", { sent: done.sent }));
    },
    retry: async () => {
      const done = await taxApi.retryEtims();
      toast.success(msg("filing.etims.retryDone", { count: done.retried }));
    },
  };
  return (
    <>
      <PageHeader
        title={msg("menu.tax.etims")}
        description={msg("filing.etims.intro")}
        actions={
          canSend && (
            <>
              {stuck.length > 0 && (
                <Button variant="secondary" onClick={() => setDoing("retry")}>
                  {msg("filing.etims.retry")}
                </Button>
              )}
              <Button variant="secondary" onClick={() => setDoing("queue")}>
                {msg("filing.etims.queue")}
              </Button>
              <Button
                disabled={!setup.data?.enabled || waiting.length === 0}
                onClick={() => setDoing("send")}
              >
                {msg("filing.etims.send")}
              </Button>
            </>
          )
        }
      />
      <div className="space-y-4">
        {setup.data && !setup.data.enabled && <Alert>{msg("filing.etims.off")}</Alert>}
        {setup.data?.simulated && <Alert tone="warning">{msg("filing.etims.simulated")}</Alert>}
        {setup.data?.enabled && !setup.data.pin && <Alert tone="warning">{msg("filing.etims.noPin")}</Alert>}
        <QueryState query={documents}>
          {(all) => (
            <DataTable
              label={msg("menu.tax.etims")}
              columns={columns}
              rows={all.filter((d) => !status || d.status === status).reverse()}
              rowId={(d) => d.documentNumber}
              toolbar={
                <>
                  <DateRange value={range} onChange={setRange} />
                  <Select
                    aria-label={msg("ledger.col.status")}
                    value={status}
                    onChange={(e) => setStatus(e.target.value as Status | "")}
                  >
                    <option value="">{msg("prj.view.all")}</option>
                    {statuses.map((s) => (
                      <option key={s} value={s}>
                        {msg(`filing.etims.${s}`)}
                      </option>
                    ))}
                  </Select>
                </>
              }
              empty={<EmptyState title={msg("filing.etims.empty")} />}
            />
          )}
        </QueryState>
      </div>
      {doing && (
        <ActionDialog
          open
          onClose={() => setDoing(null)}
          title={msg(`filing.etims.${doing}Title`)}
          description={msg(`filing.etims.${doing}Body`, {
            from: formatDate(range.from),
            to: formatDate(range.to),
          })}
          submitLabel={msg(`filing.etims.${doing}`)}
          action={actions[doing]}
          refresh={refresh}
        />
      )}
    </>
  );
}
