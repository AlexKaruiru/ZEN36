"use client";

import { useQuery } from "@tanstack/react-query";
import { useEffect, useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { QueryState } from "@/components/query-state";
import {
  Alert,
  AmountInput,
  Button,
  Card,
  CardBody,
  type Column,
  DataTable,
  EmptyState,
  Facts,
  Field,
  Input,
  PageHeader,
  Section,
  StatementTable,
  toast,
} from "@/components/ui";
import { useCan, useScreenTab } from "@/components/workspace/workspace";
import {
  type Obligation,
  type ReturnDocument,
  type ReturnKey,
  type TaxReturn,
  taxApi,
} from "@/lib/api/tax/tax";
import {
  endOfMonth,
  formatDate,
  formatDateTime,
  formatMoney,
  formatMonth,
  formatNumber,
  parseAmount,
  today,
} from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { FilingBadge, monthOf, refresh, useObligations } from "./shared";

/** One tax for one month: work it out, file it, pay it. Also opens for a month nobody has prepared yet. */
export default function TaxReturnScreen() {
  const { code = "", year, month } = useScreenTab().params;
  const key = { code, year: Number(year), month: Number(month) };
  const obligations = useObligations();
  const read = useQuery({ queryKey: ["tax", "return", key], queryFn: () => taxApi.return(key) });
  return (
    <QueryState query={obligations}>
      {(all) => {
        const obligation = all.find((o) => o.code === code);
        if (!obligation) return <EmptyState title={msg("filing.obligation.unknown", { code })} />;
        return (
          <QueryState query={read}>
            {(r) => <ReturnPage id={key} obligation={obligation} tax={r} />}
          </QueryState>
        );
      }}
    </QueryState>
  );
}

type Doing = "prepare" | "file" | "pay";

function ReturnPage({
  id,
  obligation,
  tax,
}: {
  id: ReturnKey;
  obligation: Obligation;
  tax: TaxReturn | null;
}) {
  const { setTitle } = useScreenTab();
  const first = monthOf(`${id.year}-${String(id.month).padStart(2, "0")}`);
  const title = `${obligation.name}, ${formatMonth(first)}`;
  useEffect(() => setTitle(title), [setTitle, title]);
  const canPrepare = useCan("tax.returns.prepare");
  const canFile = useCan("tax.returns.file");
  const [doing, setDoing] = useState<Doing | null>(null);
  const ended = endOfMonth(first) < today();
  const draft = tax?.status === "Draft";
  return (
    <>
      <PageHeader
        title={
          <span className="flex flex-wrap items-center gap-3">
            {title}
            {tax && <FilingBadge status={tax.status} />}
          </span>
        }
        description={msg("filing.dueOn", { day: formatDate(dueDate(first, obligation.dueDay)) })}
        actions={
          <>
            {canPrepare && ended && (!tax || draft) && (
              <Button
                variant={tax && !tax.changed ? "secondary" : "primary"}
                onClick={() => setDoing("prepare")}
              >
                {msg(tax ? "filing.prepareAgain" : "filing.prepare")}
              </Button>
            )}
            {canFile && draft && (
              <Button disabled={tax.changed} onClick={() => setDoing("file")}>
                {msg("filing.file")}
              </Button>
            )}
            {canFile && tax?.status === "Filed" && tax.payable > 0 && (
              <Button onClick={() => setDoing("pay")}>{msg("filing.pay")}</Button>
            )}
          </>
        }
      />
      <div className="space-y-6">
        {!tax && (
          <EmptyState
            title={msg(ended ? "filing.notPreparedYet" : "filing.monthOpen")}
            description={ended && msg(`filing.kindBody.${obligation.kind}`)}
          />
        )}
        {tax?.changed && (
          <Alert tone="warning">{msg(draft ? "filing.changedDraft" : "filing.changedFiled")}</Alert>
        )}
        {tax && tax.warnings.length > 0 && (
          <Alert tone="warning" title={msg("filing.check")}>
            {tax.warnings.map((w) => (
              <p key={w}>{w}</p>
            ))}
          </Alert>
        )}
        {tax && tax.status !== "Draft" && <Filing tax={tax} />}
        {tax && (tax.kind === "Vat" ? <VatStatement tax={tax} /> : <Amount tax={tax} />)}
        {tax?.kind === "Vat" && <Documents id={id} />}
      </div>
      {doing && (
        <Step doing={doing} id={id} kind={obligation.kind} tax={tax} onClose={() => setDoing(null)} />
      )}
    </>
  );
}

/** The due day of the month after. */
const dueDate = (first: string, day: number) => {
  const next = new Date(`${endOfMonth(first)}T00:00:00Z`);
  next.setUTCDate(next.getUTCDate() + day);
  return next.toISOString().slice(0, 10);
};

const Filing = ({ tax }: { tax: TaxReturn }) => (
  <Card>
    <CardBody>
      <Facts
        items={[
          { label: msg("filing.acknowledgement"), value: tax.acknowledgementNo },
          { label: msg("filing.filedOn"), value: tax.filedAt && formatDateTime(tax.filedAt) },
          { label: msg("filing.filedBy"), value: tax.filedBy },
          { label: msg("filing.paymentReference"), value: tax.paymentReference },
          { label: msg("filing.paidOn"), value: tax.paidOn && formatDate(tax.paidOn) },
        ]}
      />
    </CardBody>
  </Card>
);

const Amount = ({ tax }: { tax: TaxReturn }) => (
  <Card>
    <CardBody>
      <p className="text-muted text-sm">{msg("filing.toPay")}</p>
      <p className="font-semibold text-2xl tabular-nums">{formatMoney(tax.payable)}</p>
      <p className="text-muted text-sm">{msg(`filing.kindBody.${tax.kind}`)}</p>
    </CardBody>
  </Card>
);

function VatStatement({ tax }: { tax: TaxReturn }) {
  const row = (id: "taxableSales" | "zeroRatedSales" | "exemptSales", vat: number | null) => ({
    id,
    name: msg(`filing.vat.${id}`),
    amounts: [tax[id], vat],
  });
  const less = (id: "inputTax" | "withholdingCredits" | "creditBroughtForward") => ({
    id,
    name: msg(`filing.vat.${id}`),
    amounts: [null, 0 - tax[id]],
  });
  return (
    <StatementTable
      label={msg("filing.vat.how")}
      first={msg("filing.vat.how")}
      columns={[msg("filing.vat.value"), msg("filing.vat.vat")]}
      parts={[
        {
          title: msg("filing.vat.sales"),
          rows: [row("taxableSales", tax.outputTax), row("zeroRatedSales", 0), row("exemptSales", null)],
          total: { label: msg("filing.vat.outputTax"), amounts: [null, tax.outputTax] },
        },
        {
          title: msg("filing.vat.less"),
          rows: [
            { ...less("inputTax"), amounts: [tax.taxablePurchases, 0 - tax.inputTax] },
            less("withholdingCredits"),
            less("creditBroughtForward"),
          ],
        },
        {
          strong: true,
          total:
            tax.creditCarriedForward > 0
              ? { label: msg("filing.vat.creditCarriedForward"), amounts: [null, tax.creditCarriedForward] }
              : { label: msg("filing.toPay"), amounts: [null, tax.payable] },
        },
      ]}
    />
  );
}

const documentColumns: Column<ReturnDocument>[] = [
  {
    accessorKey: "number",
    header: msg("ledger.col.number"),
    meta: { primary: true },
  },
  { id: "kind", accessorFn: (d) => msg(`filing.document.${d.kind}`), header: msg("filing.document") },
  {
    accessorKey: "date",
    header: msg("ledger.journal.date"),
    cell: ({ row }) => formatDate(row.original.date),
  },
  { accessorKey: "partyName", header: msg("filing.party") },
  {
    id: "pin",
    accessorFn: (d) => d.partyPin ?? "",
    header: msg("filing.pin"),
    cell: ({ row: { original: d } }) =>
      d.partyPin ||
      (d.kind === "Purchase" && d.tax > 0 && <span className="text-warning">{msg("filing.noPin")}</span>),
  },
  {
    id: "code",
    accessorFn: (d) => `${d.taxCode} (${formatNumber(d.taxRate)}%)`,
    header: msg("doc.taxCode"),
  },
  {
    accessorKey: "net",
    header: msg("filing.vat.value"),
    meta: { numeric: true },
    cell: ({ row }) => formatMoney(row.original.net),
  },
  {
    accessorKey: "tax",
    header: msg("filing.vat.vat"),
    meta: { numeric: true },
    cell: ({ row }) => formatMoney(row.original.tax),
  },
];

/** The invoices and bills the figures come from, to check them against. */
function Documents({ id }: { id: ReturnKey }) {
  const documents = useQuery({
    queryKey: ["tax", "documents", id],
    queryFn: () => taxApi.documents(id),
  });
  return (
    <Section title={msg("filing.documents")} description={msg("filing.documentsBody")}>
      <QueryState query={documents}>
        {(rows) => (
          <DataTable
            label={msg("filing.documents")}
            columns={documentColumns}
            rows={rows}
            rowId={(d) => `${d.kind} ${d.number} ${d.taxCode} ${d.taxRate}`}
            empty={<EmptyState title={msg("filing.documents.empty")} />}
          />
        )}
      </QueryState>
    </Section>
  );
}

function Step({
  doing,
  id,
  kind,
  tax,
  onClose,
}: {
  doing: Doing;
  id: ReturnKey;
  kind: Obligation["kind"];
  tax: TaxReturn | null;
  onClose: () => void;
}) {
  const byHand = doing === "prepare" && kind === "Manual";
  // Payroll knows what is owed of its taxes: that is what the amount starts from until something is typed.
  const { data: payroll } = useQuery({
    queryKey: ["tax", "payroll-amount", id],
    queryFn: () => taxApi.payrollAmount(id),
    enabled: byHand,
  });
  const owed = payroll?.amount ?? null;
  const [typed, setAmount] = useState<string | null>(null);
  const amount = typed ?? (owed ?? tax?.payable ?? "").toString();
  const [reference, setReference] = useState("");
  const [paidOn, setPaidOn] = useState(today());
  const actions = {
    prepare: () => taxApi.prepare(id, byHand ? parseAmount(amount) : null),
    file: () => taxApi.file(id, reference.trim()),
    pay: () => taxApi.pay(id, { paymentReference: reference.trim(), paidOn }),
  };
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg(`filing.${doing}.title`)}
      description={msg(byHand ? "filing.kindBody.Manual" : `filing.${doing}.body`)}
      submitLabel={msg(doing === "prepare" && tax ? "filing.prepareAgain" : `filing.${doing}`)}
      action={actions[doing]}
      refresh={refresh}
      onDone={() => toast.success(msg(`filing.${doing}.done`))}
    >
      {byHand && (
        <Field
          label={msg("filing.toPay")}
          required
          hint={owed !== null && msg("filing.fromPayroll", { amount: formatMoney(owed) })}
        >
          <AmountInput value={amount} onChange={(e) => setAmount(e.target.value)} />
        </Field>
      )}
      {doing === "file" && (
        <Field label={msg("filing.acknowledgement")} required hint={msg("filing.acknowledgementHint")}>
          <Input value={reference} maxLength={50} onChange={(e) => setReference(e.target.value)} />
        </Field>
      )}
      {doing === "pay" && (
        <>
          <Field label={msg("filing.paymentReference")} required hint={msg("filing.paymentReferenceHint")}>
            <Input value={reference} maxLength={50} onChange={(e) => setReference(e.target.value)} />
          </Field>
          <Field label={msg("filing.paidOn")} required>
            <Input type="date" max={today()} value={paidOn} onChange={(e) => setPaidOn(e.target.value)} />
          </Field>
        </>
      )}
    </ActionDialog>
  );
}
