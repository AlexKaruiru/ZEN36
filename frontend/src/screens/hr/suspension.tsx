"use client";

import { useQuery } from "@tanstack/react-query";
import { useEffect, useState } from "react";
import { QueryState } from "@/components/query-state";
import {
  Alert,
  Button,
  Card,
  CardBody,
  type Column,
  DataTable,
  EmptyState,
  Facts,
  PageHeader,
  Section,
} from "@/components/ui";
import { ScreenLink, useCan, useScreenTab } from "@/components/workspace/workspace";
import { type Suspension, suspensionsApi } from "@/lib/api/hr/contracts";
import { formatDate, formatDateTime, formatMoney, formatMonth, formatNumber } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { NoticeDialog } from "./leaving-parts";
import { CancelDialog } from "./reason-dialog";
import { paths, useEmployees } from "./shared";
import { EndSuspensionDialog, SuspensionBadge, SuspensionDialog } from "./suspension-parts";

export default function SuspensionScreen() {
  const id = useScreenTab().params.id ?? "";
  const suspension = useQuery({ queryKey: ["hr", "suspension", id], queryFn: () => suspensionsApi.get(id) });
  return <QueryState query={suspension}>{(s) => <SuspensionPage suspension={s} />}</QueryState>;
}

type Month = Suspension["months"][number];

const monthColumns: Column<Month>[] = [
  {
    accessorKey: "period",
    header: msg("asset.month"),
    meta: { primary: true },
    cell: ({ row }) => formatMonth(row.original.period),
  },
  { accessorKey: "runNumber", header: msg("ledger.col.number") },
  {
    accessorKey: "days",
    header: msg("hr.suspension.days"),
    meta: { numeric: true },
    cell: ({ row }) => formatNumber(row.original.days),
  },
  {
    accessorKey: "withheld",
    header: msg("hr.suspension.withheld"),
    meta: { numeric: true },
    cell: ({ row }) => formatMoney(row.original.withheld),
  },
];

function SuspensionPage({ suspension: s }: { suspension: Suspension }) {
  const { setTitle } = useScreenTab();
  useEffect(() => setTitle(s.employeeName), [setTitle, s.employeeName]);
  const manages = useCan("hr.leaving.manage");
  const [doing, setDoing] = useState<"change" | "end" | "cancel" | "leave" | null>(null);
  const close = () => setDoing(null);
  const isOpen = s.endedOn === null && s.cancelledAt === null;
  const { data: staff } = useEmployees();
  const stays = staff?.some((e) => e.code === s.employeeCode && e.exitDate === null && !e.hasGivenNotice);
  const withheld = s.months.reduce((sum, m) => sum + m.withheld, 0);
  return (
    <>
      <PageHeader
        title={
          <span className="flex items-center gap-3">
            {s.employeeName}
            <SuspensionBadge state={s.state} />
          </span>
        }
        description={s.number}
        actions={
          manages && (
            <>
              {isOpen && (
                <>
                  <Button variant="secondary" onClick={() => setDoing("cancel")}>
                    {msg("hr.suspension.cancel")}
                  </Button>
                  <Button variant="secondary" onClick={() => setDoing("change")}>
                    {msg("common.edit")}
                  </Button>
                  <Button onClick={() => setDoing("end")}>{msg("hr.suspension.end")}</Button>
                </>
              )}
              {s.outcome === "Dismissed" && stays && (
                <Button onClick={() => setDoing("leave")}>{msg("hr.contract.letGo")}</Button>
              )}
            </>
          )
        }
      />
      <div className="space-y-6">
        {s.outcome === "Dismissed" && stays && (
          <Alert tone="warning">{msg("hr.suspension.dismissedBody")}</Alert>
        )}
        {s.outcome === "Cleared" && withheld > 0 && (
          <Alert>{msg("hr.suspension.clearedBody", { amount: formatMoney(withheld) })}</Alert>
        )}
        <Card>
          <CardBody>
            <Facts
              items={[
                {
                  label: msg("hr.staffNo"),
                  value: (
                    <ScreenLink
                      className="text-primary underline"
                      href={`${paths.employees}/${encodeURIComponent(s.employeeCode)}`}
                    >
                      {s.employeeCode}
                    </ScreenLink>
                  ),
                },
                { label: msg("hr.suspension.from"), value: formatDate(s.fromDate) },
                { label: msg("hr.suspension.until"), value: s.expectedUntil && formatDate(s.expectedUntil) },
                { label: msg("hr.suspension.lastDay"), value: s.endedOn && formatDate(s.endedOn) },
                { label: msg("hr.suspension.pay"), value: `${formatNumber(s.payPercent)}%` },
                {
                  label: msg("hr.suspension.signIn"),
                  value: msg(s.closeSignIn ? "hr.suspension.signIn.closed" : "hr.suspension.signIn.open"),
                },
                { label: msg("hr.leave.reason"), value: s.reason, wide: true },
                {
                  label: msg("hr.suspension.outcome"),
                  value: s.outcome && msg(`hr.suspension.outcome.${s.outcome}`),
                },
                { label: msg("hr.leaving.note"), value: s.endNote, wide: true },
                { label: msg("hr.suspension.createdBy"), value: s.createdBy },
                { label: msg("hr.suspension.endedBy"), value: s.endedBy },
                { label: msg("hr.leave.cancelledBy"), value: s.cancelledBy },
                {
                  label: msg("hr.leave.cancelledAt"),
                  value: s.cancelledAt && formatDateTime(s.cancelledAt),
                },
                { label: msg("hr.leave.cancelReason"), value: s.cancelReason, wide: true },
              ]}
            />
          </CardBody>
        </Card>
        {s.cancelledAt === null && (
          <Section title={msg("hr.suspension.months")}>
            <DataTable
              label={msg("hr.suspension.months")}
              columns={monthColumns}
              rows={s.months}
              rowId={(m) => m.runNumber}
              searchable={false}
              empty={<EmptyState title={msg("hr.suspension.noMonths")} />}
            />
          </Section>
        )}
      </div>
      {doing === "change" && <SuspensionDialog suspension={s} onClose={close} />}
      {doing === "end" && <EndSuspensionDialog suspension={s} onClose={close} />}
      {doing === "leave" && (
        <NoticeDialog
          employeeCode={s.employeeCode}
          reason="Dismissed"
          lastDay={s.endedOn ?? ""}
          onClose={close}
        />
      )}
      {doing === "cancel" && (
        <CancelDialog
          number={s.number}
          description={msg("hr.suspension.cancelBody")}
          action={(reason) => suspensionsApi.cancel(s.id, reason)}
          onClose={close}
        />
      )}
    </>
  );
}
