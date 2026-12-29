"use client";

import { useQuery, useQueryClient } from "@tanstack/react-query";
import { useEffect, useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { ApprovalActions, approvalFacts } from "@/components/approval-actions";
import { CorrectButton } from "@/components/documents/correct";
import { EmailButton } from "@/components/documents/email";
import { PreviewButton } from "@/components/documents/preview";
import { Totals } from "@/components/ledger/document-lines";
import { partyEmail, receivables } from "@/components/ledger/trade";
import { QueryState } from "@/components/query-state";
import {
  Button,
  Card,
  CardBody,
  type Column,
  DataTable,
  Facts,
  Field,
  Input,
  PageHeader,
  toast,
} from "@/components/ui";
import { useCan, useScreenTab, useWorkspace } from "@/components/workspace/workspace";
import { quotesApi, type SalesQuote } from "@/lib/api/sales/quotes";
import { markOf } from "@/lib/documents/approval";
import { addDays, formatDate, formatMoney, formatNumber, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { quotePaper } from "./papers";
import { CustomerName } from "./pickers";
import { OrderLink, paths, priceColumn, QuoteBadge, quoteState } from "./shared";

type Line = SalesQuote["lines"][number];

const columns: Column<Line>[] = [
  { accessorKey: "description", header: msg("doc.line"), meta: { primary: true } },
  {
    id: "target",
    accessorFn: (l) => l.itemCode ?? l.incomeAccountCode,
    header: msg("stock.itemOrAccount"),
  },
  {
    accessorKey: "quantity",
    header: msg("doc.quantity"),
    meta: { numeric: true },
    cell: ({ row }) => formatNumber(row.original.quantity),
  },
  priceColumn<Line>(),
  { accessorKey: "taxCode", header: msg("doc.taxCode") },
  {
    accessorKey: "net",
    header: msg("doc.net"),
    meta: { numeric: true },
    cell: ({ row }) => formatMoney(row.original.net),
  },
];

export default function QuoteScreen() {
  const id = useScreenTab().params.id ?? "";
  const quote = useQuery({ queryKey: ["sales", "quote", id], queryFn: () => quotesApi.one(id) });
  return <QueryState query={quote}>{(q) => <QuotePage quote={q} />}</QueryState>;
}

function QuotePage({ quote }: { quote: SalesQuote }) {
  const { setTitle } = useScreenTab();
  useEffect(() => setTitle(quote.number), [setTitle, quote.number]);
  const { open } = useWorkspace();
  const queries = useQueryClient();
  const mayEdit = useCan("sales.orders.edit");
  const [doing, setDoing] = useState<"decline" | "extend" | null>(null);
  const waits = quote.status === "Approved" && quote.outcome === "Open";
  const expired = quoteState(quote) === "expired";
  const path = `${paths.quotes}/${quote.id}`;
  const { customerCode } = quote;

  return (
    <>
      <PageHeader
        title={
          <span className="flex items-center gap-3">
            {quote.number}
            <QuoteBadge quote={quote} />
          </span>
        }
        description={quote.customerName}
        actions={
          <>
            <PreviewButton of={() => quotePaper(quote)} />
            <EmailButton
              of={() => quotePaper(quote)}
              to={async () => (customerCode ? partyEmail(queries, receivables, customerCode) : null)}
              name={quote.customerName}
              mark={markOf(quote)}
            />
            <CorrectButton record={quote} permission="sales.orders.edit" path={path} />
            <ApprovalActions
              name={quote.number}
              record={quote}
              permission="sales.orders.approve"
              effect={msg("quote.approveEffect")}
              approve={(remarks) => quotesApi.decide(quote, "approve", remarks)}
              reject={(remarks) => quotesApi.decide(quote, "reject", remarks)}
              refresh={[["sales"]]}
            />
            {mayEdit && waits && (
              <>
                <Button variant="secondary" onClick={() => setDoing("decline")}>
                  {msg("quote.decline")}
                </Button>
                <Button variant={expired ? "primary" : "secondary"} onClick={() => setDoing("extend")}>
                  {msg("quote.extend")}
                </Button>
                {!expired && <Button onClick={() => open(`${path}/order`)}>{msg("quote.makeOrder")}</Button>}
              </>
            )}
          </>
        }
      />
      <div className="space-y-6">
        <Card>
          <CardBody>
            <Facts
              items={[
                {
                  label: msg(customerCode ? "ar.party" : "quote.for"),
                  value: customerCode ? (
                    <CustomerName code={customerCode} name={quote.customerName} />
                  ) : (
                    quote.customerName
                  ),
                },
                { label: msg("quote.date"), value: formatDate(quote.quoteDate) },
                { label: msg("quote.validUntil"), value: formatDate(quote.validUntil) },
                { label: msg("ledger.journal.reference"), value: quote.reference },
                {
                  label: msg("so.one"),
                  value: quote.orderId && quote.orderNumber && (
                    <OrderLink id={quote.orderId} number={quote.orderNumber} />
                  ),
                },
                { label: msg("quote.declineReason"), value: quote.declineReason },
                ...approvalFacts(quote),
                { label: msg("doc.notes"), value: quote.notes, wide: true },
              ]}
            />
          </CardBody>
        </Card>
        <DataTable
          label={msg("quote.lines")}
          columns={columns}
          rows={quote.lines}
          rowId={(l) => String(l.lineNo)}
          searchable={false}
          pageSize={100}
        />
        <div className="flex justify-end">
          <Totals
            net={quote.netTotal}
            tax={quote.taxTotal}
            gross={quote.netTotal + quote.taxTotal}
            currency={quote.currencyCode}
          />
        </div>
      </div>
      {doing === "decline" && <DeclineDialog quote={quote} onClose={() => setDoing(null)} />}
      {doing === "extend" && <ExtendDialog quote={quote} onClose={() => setDoing(null)} />}
    </>
  );
}

function DeclineDialog({ quote, onClose }: { quote: SalesQuote; onClose: () => void }) {
  const [reason, setReason] = useState("");
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={`${msg("quote.decline")}: ${quote.number}`}
      description={msg("quote.declineBody")}
      submitLabel={msg("quote.decline")}
      danger
      action={() => quotesApi.decline(quote.id, reason)}
      refresh={[["sales"]]}
      onDone={() => toast.success(msg("party.saved", { name: quote.number }))}
    >
      <Field label={msg("quote.declineReason")} required>
        <Input value={reason} maxLength={200} onChange={(e) => setReason(e.target.value)} />
      </Field>
    </ActionDialog>
  );
}

function ExtendDialog({ quote, onClose }: { quote: SalesQuote; onClose: () => void }) {
  const from = quote.validUntil < today() ? today() : addDays(quote.validUntil, 1);
  const [validUntil, setValidUntil] = useState(() => addDays(from, 14));
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={`${msg("quote.extend")}: ${quote.number}`}
      description={msg("quote.extendBody")}
      submitLabel={msg("quote.extend")}
      action={() => quotesApi.extend(quote.id, validUntil)}
      refresh={[["sales"]]}
      onDone={(q) => toast.success(msg("quote.extended", { name: q.number, date: formatDate(q.validUntil) }))}
    >
      <Field label={msg("quote.validUntil")} required className="max-w-48">
        <Input type="date" min={from} value={validUntil} onChange={(e) => setValidUntil(e.target.value)} />
      </Field>
    </ActionDialog>
  );
}
