"use client";

import { Badge, Button, type Column, DataTable, EmptyState, TextLink } from "@/components/ui";
import { ScreenLink, useCan } from "@/components/workspace/workspace";
import type { ProjectInvoice } from "@/lib/api/projects/projects";
import { formatDate, formatMoney } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";

/** The invoices made for a project; they open in receivables for who may see those. */
export function ProjectInvoices({
  invoices,
  onFree,
}: {
  invoices: ProjectInvoice[];
  /** Frees what a rejected invoice billed; without it the table only shows. */
  onFree?: (invoice: ProjectInvoice) => void;
}) {
  const opens = useCan("fin.ar.view");
  const columns: Column<ProjectInvoice>[] = [
    {
      accessorKey: "invoiceNumber",
      header: msg("ledger.col.number"),
      meta: { primary: true },
      cell: ({ row: { original: i } }) =>
        opens && i.invoiceId ? (
          <TextLink asChild>
            <ScreenLink href={`/ledger/receivables/invoices/${i.invoiceId}`}>{i.invoiceNumber}</ScreenLink>
          </TextLink>
        ) : (
          i.invoiceNumber
        ),
    },
    {
      accessorKey: "invoiceDate",
      header: msg("ledger.journal.date"),
      cell: ({ row }) => formatDate(row.original.invoiceDate),
    },
    {
      id: "for",
      accessorFn: (i) =>
        i.kind === "Milestone"
          ? msg("prj.milestone.one")
          : msg("prj.upToDay", { day: i.upTo ? formatDate(i.upTo) : "" }),
      header: msg("prj.for"),
    },
    {
      accessorKey: "amount",
      header: msg("prj.amountBeforeTax"),
      meta: { numeric: true },
      cell: ({ row }) => formatMoney(row.original.amount),
    },
    {
      accessorKey: "posted",
      header: msg("ledger.col.status"),
      cell: ({ row }) =>
        row.original.rejected ? (
          <Badge tone="danger">{msg("prj.invoice.rejected")}</Badge>
        ) : row.original.posted ? (
          <Badge tone="success">{msg("prj.invoice.posted")}</Badge>
        ) : (
          <Badge tone="warning">{msg("prj.invoice.notPosted")}</Badge>
        ),
    },
    ...(onFree && invoices.some((i) => i.canFree)
      ? [
          {
            id: "free",
            header: "",
            cell: ({ row }) =>
              row.original.canFree && (
                <Button size="sm" variant="secondary" onClick={() => onFree(row.original)}>
                  {msg("prj.invoice.free")}
                </Button>
              ),
          } satisfies Column<ProjectInvoice>,
        ]
      : []),
  ];
  return (
    <DataTable
      label={msg("prj.invoices")}
      columns={columns}
      rows={[...invoices].reverse()}
      rowId={(i) => i.reference}
      searchable={false}
      empty={<EmptyState title={msg("prj.invoices.empty")} />}
    />
  );
}
