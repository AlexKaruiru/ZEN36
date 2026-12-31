"use client";

import { useQuery } from "@tanstack/react-query";
import { useEffect, useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { PreviewButton } from "@/components/documents/preview";
import { isRefused, PostAgain } from "@/components/posting";
import { QueryState } from "@/components/query-state";
import {
  Alert,
  Badge,
  Button,
  Card,
  CardBody,
  type Column,
  DataTable,
  Dialog,
  EmptyState,
  Facts,
  Field,
  PageHeader,
  Section,
  Textarea,
  toast,
} from "@/components/ui";
import { useCan, useScreenTab } from "@/components/workspace/workspace";
import { posApi, type Sale, type Shift } from "@/lib/api/pos/pos";
import { formatDateTime, formatMoney, formatNumber } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { CashMoved, MoveCashDialog } from "./cash-movements";
import { shiftPaper } from "./papers";
import {
  asPosted,
  CloseShiftDialog,
  CountLaterDialog,
  Difference,
  moneyOrNot,
  Receipt,
  ShiftBadge,
} from "./shared";

const columns: Column<Sale>[] = [
  { accessorKey: "number", header: msg("sale.receipt"), meta: { primary: true } },
  {
    accessorKey: "soldAt",
    header: msg("sale.soldAt"),
    enableGlobalFilter: false,
    cell: ({ row }) => formatDateTime(row.original.soldAt),
  },
  { accessorKey: "customerName", header: msg("sale.customer") },
  {
    id: "paidBy",
    header: msg("shift.paidBy"),
    accessorFn: (s) => [...new Set(s.payments.map((p) => p.methodCode))].join(", "),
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
    enableGlobalFilter: false,
    cell: ({ row }) => <SaleBadge sale={row.original} />,
  },
];

function SaleBadge({ sale }: { sale: Sale }) {
  return sale.status === "Voided" ? (
    <Badge tone="danger">{msg("sale.voided")}</Badge>
  ) : (
    <Badge tone="success">{msg("sale.sold")}</Badge>
  );
}

export default function ShiftScreen() {
  const id = useScreenTab().params.id ?? "";
  const shift = useQuery({ queryKey: ["pos", "shift", id], queryFn: () => posApi.shift(id) });
  return <QueryState query={shift}>{(s) => <ShiftPage shift={s} />}</QueryState>;
}

function ShiftPage({ shift }: { shift: Shift }) {
  const { setTitle } = useScreenTab();
  const canClose = useCan("pos.shifts.close");
  const canVoid = useCan("pos.sales.void") && shift.status === "Open";
  const [doing, setDoing] = useState<
    { what: "close" | "end" | "cash" } | { what: "show" | "void"; sale: Sale } | null
  >(null);
  const sales = useQuery({
    queryKey: ["pos", "shift", shift.id, "sales"],
    queryFn: () => posApi.shiftSales(shift.id),
  });
  useEffect(() => setTitle(shift.number), [setTitle, shift.number]);
  const close = () => setDoing(null);
  return (
    <>
      <PageHeader
        title={
          <span className="flex items-center gap-3">
            {shift.number}
            <ShiftBadge shift={shift} />
          </span>
        }
        description={shift.closeNote}
        actions={
          <>
            <PreviewButton of={() => shiftPaper(shift)} />
            {canClose && shift.status === "Open" && (
              <>
                <Button variant="secondary" onClick={() => setDoing({ what: "cash" })}>
                  {msg("cash.move")}
                </Button>
                <Button variant="secondary" onClick={() => setDoing({ what: "end" })}>
                  {msg("shift.end")}
                </Button>
              </>
            )}
            {canClose && shift.status !== "Closed" && (
              <Button onClick={() => setDoing({ what: "close" })}>
                {msg(shift.status === "Open" ? "shift.close" : "shift.countNow")}
              </Button>
            )}
            <PostAgain
              record={asPosted(shift)}
              permission="pos.posting.retry"
              post={() => posApi.postShift(shift.id)}
              refresh={[["pos"], ["inv"], ["ledger"]]}
            />
          </>
        }
      />
      <div className="space-y-6">
        {isRefused(asPosted(shift)) && (
          <Alert tone="danger" title={msg("shift.refusedTitle")}>
            {shift.postingError}
          </Alert>
        )}
        <Card>
          <CardBody>
            <Facts
              items={[
                { label: msg("till.one"), value: shift.tillCode },
                { label: msg("shift.cashier"), value: shift.cashier },
                { label: msg("shift.openedAt"), value: formatDateTime(shift.openedAt) },
                {
                  label: msg("shift.endedAt"),
                  value: shift.endedAt !== shift.closedAt && shift.endedAt && formatDateTime(shift.endedAt),
                },
                { label: msg("shift.closedAt"), value: shift.closedAt && formatDateTime(shift.closedAt) },
                { label: msg("shift.gross"), value: moneyOrNot(shift.grossSales) },
                { label: msg("sale.taxIncluded"), value: moneyOrNot(shift.taxTotal) },
                { label: msg("shift.count"), value: formatNumber(shift.salesCount) },
                { label: msg("shift.voidedCount"), value: formatNumber(shift.voidedCount) },
                { label: msg("shift.cashTaken"), value: moneyOrNot(shift.cashTaken) },
                ...shift.payments
                  .filter((p) => p.kind !== "Cash") // cash is there already, less the change
                  .map((p) => ({ label: p.methodCode, value: formatMoney(p.amount) })),
              ]}
            />
            {shift.grossSales === null && <p className="mt-4 text-muted text-sm">{msg("shift.blind")}</p>}
          </CardBody>
        </Card>
        <Section title={msg("shift.drawer")}>
          <Card>
            <CardBody>
              <Facts
                items={[
                  { label: msg("shift.float"), value: formatMoney(shift.openingFloat) },
                  { label: msg("shift.cashIn"), value: shift.cashIn > 0 && formatMoney(shift.cashIn) },
                  { label: msg("shift.cashOut"), value: shift.cashOut > 0 && formatMoney(shift.cashOut) },
                  {
                    label: msg("shift.expected"),
                    value: typeof shift.expectedCash === "number" && formatMoney(shift.expectedCash),
                  },
                  {
                    label: msg("shift.counted"),
                    value: typeof shift.countedCash === "number" && formatMoney(shift.countedCash),
                  },
                  {
                    label: msg("shift.difference"),
                    value: typeof shift.variance === "number" && <Difference variance={shift.variance} />,
                  },
                  { label: msg("shift.journal"), value: shift.journalNumber },
                  { label: msg("dn.stockDocument"), value: shift.stockIssueNumber },
                ]}
              />
            </CardBody>
          </Card>
        </Section>
        <CashMoved shift={shift} />
        <Section title={msg("shift.sales")}>
          <QueryState query={sales}>
            {(rows) => (
              <DataTable
                label={msg("shift.sales")}
                columns={columns}
                rows={rows}
                rowId={(s) => s.id}
                onRowClick={(sale) => setDoing({ what: "show", sale })}
                searchable={rows.length > 10}
                empty={<EmptyState title={msg("shift.noSales")} />}
              />
            )}
          </QueryState>
        </Section>
      </div>

      {doing?.what === "cash" && <MoveCashDialog shift={shift} onClose={close} />}
      {doing?.what === "end" && <CountLaterDialog shift={shift} onClose={close} />}
      {doing?.what === "close" && <CloseShiftDialog shift={shift} onClose={close} />}
      {doing?.what === "show" && (
        <Dialog
          open
          onOpenChange={(open) => !open && close()}
          title={
            <span className="flex items-center gap-3">
              {doing.sale.number}
              <SaleBadge sale={doing.sale} />
            </span>
          }
          footer={
            canVoid &&
            doing.sale.status === "Completed" && (
              <Button variant="danger" onClick={() => setDoing({ what: "void", sale: doing.sale })}>
                {msg("sale.void")}
              </Button>
            )
          }
        >
          <Receipt sale={doing.sale} />
        </Dialog>
      )}
      {doing?.what === "void" && <VoidSale sale={doing.sale} onClose={close} />}
    </>
  );
}

function VoidSale({ sale, onClose }: { sale: Sale; onClose: () => void }) {
  const [reason, setReason] = useState("");
  return (
    <ActionDialog
      open
      danger
      onClose={onClose}
      title={msg("sale.voidOne", { number: sale.number })}
      description={msg("sale.voidBody", { amount: formatMoney(sale.total) })}
      submitLabel={msg("sale.void")}
      action={() => posApi.voidSale(sale.id, reason.trim())}
      refresh={[["pos"]]}
      onDone={() => toast.success(msg("sale.isVoided", { number: sale.number }))}
    >
      <Field label={msg("approval.reason")} required>
        <Textarea value={reason} maxLength={500} rows={2} onChange={(e) => setReason(e.target.value)} />
      </Field>
    </ActionDialog>
  );
}
