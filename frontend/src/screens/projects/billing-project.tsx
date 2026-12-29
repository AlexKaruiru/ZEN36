"use client";

import { useQuery } from "@tanstack/react-query";
import { useEffect, useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { QueryState } from "@/components/query-state";
import {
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
  toast,
} from "@/components/ui";
import { useScreenTab } from "@/components/workspace/workspace";
import {
  type Milestone,
  type ProjectBilling,
  type ProjectInvoice,
  projectsApi,
} from "@/lib/api/projects/projects";
import { formatDate, formatMoney, formatNumber, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { ProjectInvoices } from "./invoices-table";
import { MilestoneTable } from "./project-parts";
import { billingText, ProjectBadge } from "./shared";

type Line = ProjectBilling["lines"][number];

const columns: Column<Line>[] = [
  { accessorKey: "description", header: msg("doc.line"), meta: { primary: true } },
  {
    accessorKey: "quantity",
    header: msg("doc.quantity"),
    meta: { numeric: true },
    cell: ({ row }) => formatNumber(row.original.quantity),
  },
  {
    accessorKey: "unitPrice",
    header: msg("doc.unitPrice"),
    meta: { numeric: true },
    cell: ({ row }) => formatMoney(row.original.unitPrice),
  },
  {
    accessorKey: "amount",
    header: msg("doc.amount"),
    meta: { numeric: true },
    cell: ({ row }) => formatMoney(row.original.amount),
  },
];

/** Makes the customer's invoices: for the hours and costs up to a day, or for a milestone that is reached. */
export default function ProjectBillingScreen() {
  const code = useScreenTab().params.code ?? "";
  const [upTo, setUpTo] = useState(today());
  const billing = useQuery({
    queryKey: ["prj", "billing", code, upTo],
    queryFn: () => projectsApi.billing(code, upTo),
    enabled: upTo !== "",
    placeholderData: (before) => before, // no jumping while the day changes
  });
  return (
    <QueryState query={billing}>
      {(b) => <BillingPage billing={b} upTo={upTo} setUpTo={setUpTo} fresh={!billing.isPlaceholderData} />}
    </QueryState>
  );
}

function BillingPage({
  billing: b,
  upTo,
  setUpTo,
  fresh,
}: {
  billing: ProjectBilling;
  upTo: string;
  setUpTo: (day: string) => void;
  /** False while the amounts are still those of another day. */
  fresh: boolean;
}) {
  const { setTitle } = useScreenTab();
  useEffect(() => setTitle(msg("prj.billing.of", { name: b.name })), [setTitle, b.name]);
  const [doing, setDoing] = useState<Milestone | "time" | null>(null);
  const [freeing, setFreeing] = useState<ProjectInvoice | null>(null);
  const milestone = doing !== null && doing !== "time" ? doing : null;
  const byTheHour = b.billing === "TimeAndMaterials";
  return (
    <>
      <PageHeader
        title={
          <span className="flex items-center gap-3">
            {b.name}
            <ProjectBadge status={b.status} />
          </span>
        }
        description={b.code}
        actions={
          byTheHour &&
          b.total > 0 && (
            <Button disabled={!fresh || upTo === ""} onClick={() => setDoing("time")}>
              {msg("prj.invoice.create")}
            </Button>
          )
        }
      />
      <div className="space-y-6">
        <Card>
          <CardBody>
            <Facts
              items={[
                { label: msg("prj.customer"), value: b.customerName },
                { label: msg("prj.billedBy"), value: billingText(b.billing) },
                {
                  label: msg("prj.contractValue"),
                  value: b.contractValue > 0 && formatMoney(b.contractValue),
                },
                { label: msg("doc.taxCode"), value: b.taxCode ?? msg("doc.noTax") },
                {
                  label: msg("prj.billed"),
                  value: formatMoney(
                    b.invoices.reduce((sum, i) => (i.rejected && !i.canFree ? sum : sum + i.amount), 0),
                  ),
                },
                { label: msg("prj.toBill"), value: byTheHour && formatMoney(b.total) },
              ]}
            />
          </CardBody>
        </Card>
        {byTheHour ? (
          <Section title={msg("prj.nextInvoice")} description={msg("prj.nextInvoiceBody")}>
            <div className="space-y-4">
              <Field label={msg("prj.upTo")} required className="max-w-48">
                <Input type="date" value={upTo} onChange={(e) => setUpTo(e.target.value)} />
              </Field>
              <DataTable
                label={msg("prj.nextInvoice")}
                columns={columns}
                rows={b.lines}
                rowId={(l) => `${l.description} ${l.unitPrice}`}
                searchable={false}
                empty={<EmptyState title={msg("prj.nothingToBill")} />}
              />
            </div>
          </Section>
        ) : (
          <Section title={msg("prj.milestones")} description={msg("prj.milestones.billBody")}>
            <MilestoneTable
              milestones={b.milestones}
              actions={(m) =>
                m.status === "Reached" && (
                  <Button size="sm" onClick={() => setDoing(m)}>
                    {msg("prj.invoice.create")}
                  </Button>
                )
              }
            />
          </Section>
        )}
        <Section title={msg("prj.invoices")}>
          <ProjectInvoices invoices={b.invoices} onFree={setFreeing} />
        </Section>
      </div>
      {freeing && (
        <ActionDialog
          open
          onClose={() => setFreeing(null)}
          title={msg("prj.invoice.free.title", { number: freeing.invoiceNumber })}
          description={msg("prj.invoice.free.body")}
          submitLabel={msg("prj.invoice.free")}
          action={() => projectsApi.freeInvoice(b.code, freeing.sequence)}
          refresh={[["prj"]]}
        />
      )}
      {doing && (
        <ActionDialog
          open
          onClose={() => setDoing(null)}
          title={msg("prj.invoice.title", {
            customer: b.customerName,
            amount: formatMoney(milestone ? milestone.amount : b.total),
          })}
          description={`${milestone ? milestone.name : msg("prj.upToDay", { day: formatDate(b.upTo) })}. ${msg("prj.invoice.body")}`}
          submitLabel={msg("prj.invoice.create")}
          action={() =>
            milestone ? projectsApi.billMilestone(b.code, milestone.id) : projectsApi.bill(b.code, b.upTo)
          }
          refresh={[["prj"], ["ledger"]]}
          onDone={(i) =>
            toast.success(msg(i.posted ? "doc.saved" : "doc.sentForApproval", { number: i.invoiceNumber }))
          }
        />
      )}
    </>
  );
}
