"use client";

import { useQuery } from "@tanstack/react-query";
import { useEffect, useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { PreviewButton } from "@/components/documents/preview";
import { receivables } from "@/components/ledger/trade";
import { QueryState } from "@/components/query-state";
import {
  Alert,
  Badge,
  Button,
  Card,
  CardBody,
  type Column,
  DataTable,
  Facts,
  PageHeader,
  Section,
  StatusBadge,
  TextLink,
} from "@/components/ui";
import { ScreenLink, useCan, useScreenTab } from "@/components/workspace/workspace";
import {
  type Bill,
  hospitalApi,
  type Payer,
  type Visit,
  type VisitInvoice,
} from "@/lib/api/hospital/hospital";
import type { Doc } from "@/lib/documents/document";
import { tableOf } from "@/lib/documents/from-columns";
import { formatDate, formatDateTime, formatMoney } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { Charges, chargeColumns } from "./charges";
import {
  PatientLink,
  payerName,
  refresh,
  StageBadge,
  useHospitalChoices,
  usePatient,
  usePayers,
} from "./shared";
import { useVisit } from "./visit";
import { PreAuthDialog } from "./visit-dialogs";

export default function BillScreen() {
  const no = useScreenTab().params.no ?? "";
  const visit = useVisit(no);
  const bill = useQuery({ queryKey: ["hospital", "bill", no], queryFn: () => hospitalApi.bill(no) });
  return (
    <QueryState query={visit}>
      {(v) => <QueryState query={bill}>{(b) => <BillPage visit={v} bill={b} />}</QueryState>}
    </QueryState>
  );
}

function BillPage({ visit, bill }: { visit: Visit; bill: Bill }) {
  const { setTitle } = useScreenTab();
  const title = msg("hospital.bill.of", { name: visit.patientName });
  useEffect(() => setTitle(title), [setTitle, title]);
  const { data: payers } = usePayers();
  const { data: choices } = useHospitalChoices();
  const canBill = useCan("hms.billing");
  const [dialog, setDialog] = useState<"bill" | "preAuth" | "reopen" | null>(null);
  const payer = payers?.find((p) => p.code === visit.payerCode);
  const isOpen = !visit.closedAt;
  const inBed = Boolean(visit.admittedAt && !visit.dischargedAt);
  const needsNumber = isOpen && Boolean(payer?.requiresPreAuth) && visit.payerTotal > 0 && !visit.preAuthNo;
  const wasRejected =
    !isOpen &&
    bill.invoices.some(
      (i) =>
        i.state === "Rejected" && !bill.invoices.some((o) => o.party === i.party && o.state !== "Rejected"),
    );
  return (
    <>
      <PageHeader
        title={
          <span className="flex flex-wrap items-center gap-3">
            {title}
            {isOpen ? <StageBadge stage={visit.stage} /> : <StatusBadge status="Closed" />}
          </span>
        }
        description={visit.visitNo}
        actions={
          <>
            <PreviewButton of={() => billPaper(visit, bill, payer, choices?.currencyCode)} />
            {isOpen && canBill && payer?.requiresPreAuth && (
              <Button variant="secondary" onClick={() => setDialog("preAuth")}>
                {msg("hospital.preAuth")}
              </Button>
            )}
            {wasRejected && canBill && (
              <Button onClick={() => setDialog("reopen")}>{msg("hospital.reopen")}</Button>
            )}
            {isOpen && canBill && (
              <Button
                disabled={inBed || needsNumber || !choices?.billingReady}
                onClick={() => setDialog("bill")}
              >
                {msg("hospital.bill.do")}
              </Button>
            )}
          </>
        }
      />
      <div className="space-y-6">
        {wasRejected && <Alert tone="warning">{msg("hospital.reopen.why")}</Alert>}
        {isOpen && inBed && <Alert>{msg("hospital.bill.inBed")}</Alert>}
        {needsNumber && (
          <Alert tone="warning">{msg("hospital.bill.needsNumber", { payer: payer?.name ?? "" })}</Alert>
        )}
        {choices && !choices.billingReady && <Alert tone="warning">{msg("hospital.bill.notReady")}</Alert>}
        <Card>
          <CardBody>
            <Facts
              items={[
                {
                  label: msg("hospital.patient"),
                  value: <PatientLink no={visit.patientNo} name={visit.patientNo} />,
                },
                { label: msg("hospital.paidBy"), value: payerName(payers, visit.payerCode) },
                { label: msg("hospital.memberNo"), value: visit.memberNo },
                { label: msg("hospital.preAuth"), value: visit.preAuthNo },
                { label: msg("hospital.arrived"), value: formatDateTime(visit.startedAt) },
                {
                  label: msg("hospital.billedAt"),
                  value: visit.closedAt && formatDateTime(visit.closedAt),
                },
              ]}
            />
          </CardBody>
        </Card>
        {bill.invoices.length > 0 && <Invoices visit={visit} bill={bill} payer={payer} />}
        <Section title={msg("hospital.charges")}>
          <Charges visit={visit} />
        </Section>
      </div>
      {dialog === "preAuth" && <PreAuthDialog visit={visit} onClose={() => setDialog(null)} />}
      {dialog === "reopen" && (
        <ActionDialog
          open
          onClose={() => setDialog(null)}
          title={msg("hospital.reopen.title", { name: visit.patientName })}
          description={msg("hospital.reopen.body")}
          submitLabel={msg("hospital.reopen")}
          action={() => hospitalApi.reopen(visit.visitNo)}
          refresh={refresh}
        />
      )}
      {dialog === "bill" && (
        <ActionDialog
          open
          onClose={() => setDialog(null)}
          title={msg("hospital.bill.title", { name: visit.patientName })}
          description={msg(visit.total > 0 ? "hospital.bill.body" : "hospital.bill.nothing")}
          submitLabel={msg("hospital.bill.do")}
          action={() => hospitalApi.billNow(visit.visitNo)}
          refresh={[...refresh, ["ledger"]]}
        >
          {visit.pendingOrders > 0 && (
            <Alert tone="warning">{msg("hospital.pending.warn", { count: visit.pendingOrders })}</Alert>
          )}
          <Facts
            items={[
              {
                label: visit.patientName,
                value: visit.patientTotal > 0 && formatMoney(visit.patientTotal),
              },
              { label: payer?.name ?? "", value: visit.payerTotal > 0 && formatMoney(visit.payerTotal) },
            ]}
          />
        </ActionDialog>
      )}
    </>
  );
}

const stateTone = { Waiting: "warning", Approved: "success", Rejected: "danger" } as const;

/** The patient's part and the payer's part are two invoices to two customers; payments are entered there. */
function Invoices({ visit, bill, payer }: { visit: Visit; bill: Bill; payer: Payer | undefined }) {
  const seesCustomers = useCan("fin.ar.view");
  const { data: patient } = usePatient(visit.patientNo);
  const customerOf = (i: VisitInvoice) =>
    i.party === "Patient" ? patient?.customerCode : payer?.customerCode;
  const nameOf = (i: VisitInvoice) =>
    i.party === "Patient" ? visit.patientName : (payer?.name ?? i.payerCode);
  const columns: Column<VisitInvoice>[] = [
    { accessorKey: "invoiceNumber", header: msg("hospital.invoice"), meta: { primary: true } },
    {
      id: "to",
      accessorFn: nameOf,
      header: msg("hospital.invoice.to"),
      cell: ({ row: { original: i } }) =>
        seesCustomers && customerOf(i) ? (
          <TextLink asChild>
            <ScreenLink href={`${receivables.paths.parties}/${customerOf(i)}`}>{nameOf(i)}</ScreenLink>
          </TextLink>
        ) : (
          nameOf(i)
        ),
    },
    {
      accessorKey: "billedOn",
      header: msg("hospital.billedAt"),
      cell: ({ row }) => formatDate(row.original.billedOn),
    },
    {
      accessorKey: "amount",
      header: msg("doc.amount"),
      meta: { numeric: true },
      cell: ({ row }) => formatMoney(row.original.amount),
    },
    {
      accessorKey: "state",
      header: msg("hospital.invoiceState"),
      cell: ({ row: { original: i } }) => (
        <Badge tone={stateTone[i.state]}>{msg(`hospital.invoiceState.${i.state}`)}</Badge>
      ),
    },
    {
      id: "claim",
      accessorFn: (i) => (i.claimStatus === "NotAClaim" ? "" : msg(`hospital.claim.${i.claimStatus}`)),
      header: msg("hospital.claim"),
      cell: ({ row: { original: i } }) =>
        i.claimStatus !== "NotAClaim" &&
        i.state !== "Rejected" && (
          <Badge tone={i.claimStatus === "Submitted" ? "success" : "warning"}>
            {msg(`hospital.claim.${i.claimStatus}`)}
          </Badge>
        ),
    },
  ];
  return (
    <Section title={msg("hospital.invoices")}>
      <DataTable
        label={msg("hospital.invoices")}
        columns={columns}
        rows={bill.invoices}
        rowId={(i) => i.invoiceNumber}
        searchable={false}
        preview={false}
      />
    </Section>
  );
}

export const billPaper = (
  visit: Visit,
  bill: Bill,
  payer: Payer | undefined,
  currency: string | null | undefined,
): Doc => ({
  title: msg("hospital.bill"),
  number: visit.visitNo,
  facts: [
    { label: msg("hospital.patient"), value: `${visit.patientName}, ${visit.patientNo}` },
    { label: msg("hospital.paidBy"), value: payer?.name ?? visit.payerCode },
    { label: msg("hospital.memberNo"), value: visit.memberNo },
    { label: msg("hospital.preAuth"), value: visit.preAuthNo },
    { label: msg("hospital.arrived"), value: formatDateTime(visit.startedAt) },
    { label: msg("hospital.discharged"), value: visit.dischargedAt && formatDateTime(visit.dischargedAt) },
    { label: msg("hospital.invoices"), value: bill.invoices.map((i) => i.invoiceNumber).join(", ") },
    { label: msg("doc.currency"), value: currency },
  ],
  tables: [tableOf(chargeColumns, visit.charges)],
  sums: [
    { label: msg("ledger.col.total"), value: visit.total },
    { label: msg("hospital.payerPays"), value: visit.payerTotal },
    { label: msg("hospital.patientPays"), value: visit.patientTotal, strong: true },
  ],
  mark: visit.closedAt ? null : msg("hospital.bill.draft"),
});
