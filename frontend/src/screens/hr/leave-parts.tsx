"use client";

import { useQuery } from "@tanstack/react-query";
import { useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { ChoiceSelect } from "@/components/choice-select";
import {
  Alert,
  Badge,
  Button,
  type Column,
  DataTable,
  EmptyState,
  Field,
  Input,
  Section,
  Select,
  StatusBadge,
  Textarea,
  toast,
} from "@/components/ui";
import { useWorkspace } from "@/components/workspace/workspace";
import { type LeaveBalance, type LeaveRequest, type LeaveYear, leaveApi } from "@/lib/api/hr/leave";
import { toProblem } from "@/lib/api/problem";
import { formatDate, formatDateTime, formatNumber } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { orNull } from "@/lib/text";
import { hasLeft, paths, refresh, useEmployees } from "./shared";

export const useLeaveTypes = () => useQuery({ queryKey: ["hr", "leave-types"], queryFn: leaveApi.types });

export function LeaveBadge({ leave }: { leave: LeaveRequest }) {
  return leave.cancelledAt ? (
    <Badge>{msg("hr.leave.cancelled")}</Badge>
  ) : (
    <StatusBadge status={leave.status} />
  );
}

const portions = [1, 0.75, 0.5, 0.25] as const;
const portionText = (portion: number) => msg(`hr.portion.${portion}` as Parameters<typeof msg>[0]);

/** "24 Dec 2026 – 02 Jan 2027", or "24 Dec 2026, half a day from 08:00". */
export function leaveDates(l: Pick<LeaveRequest, "from" | "to" | "portion" | "startTime">): string {
  if (l.portion < 1) {
    const part = portionText(l.portion).toLowerCase();
    const at = l.startTime ? ` ${msg("hr.leave.fromTime", { time: l.startTime.slice(0, 5) })}` : "";
    return `${formatDate(l.from)}, ${part}${at}`;
  }
  return l.from === l.to ? formatDate(l.from) : `${formatDate(l.from)} – ${formatDate(l.to)}`;
}

/** Asks for one's own leave, or enters it for somebody. Shows how many days it takes before it is sent. */
export function LeaveDialog({
  forOthers,
  onClose,
  onAsked,
}: {
  forOthers?: boolean;
  onClose: () => void;
  onAsked?: (leave: LeaveRequest) => void;
}) {
  const { data: types } = useLeaveTypes();
  const [employee, setEmployee] = useState("");
  const [typeCode, setType] = useState("");
  const [from, setFrom] = useState("");
  const [to, setTo] = useState("");
  const [portion, setPortion] = useState(1);
  const [startTime, setStart] = useState("");
  const [reason, setReason] = useState("");
  const oneDay = from !== "" && from === to;
  const part = oneDay ? portion : 1;
  const ready = Boolean(typeCode && from && to && from <= to);
  const count = useQuery({
    queryKey: ["hr", "leave-days", typeCode, from, to, part],
    queryFn: () => leaveApi.days(typeCode, from, to, part),
    enabled: ready,
    retry: false,
  });
  const ask = {
    typeCode,
    from,
    to,
    portion: part,
    startTime: part < 1 && startTime ? `${startTime}:00` : null,
    reason: orNull(reason),
  };
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg(forOthers ? "hr.leave.enter" : "hr.leave.ask")}
      submitLabel={msg(forOthers ? "hr.leave.enter" : "hr.leave.ask")}
      disabled={!ready || (forOthers && !employee)}
      action={() => (forOthers ? leaveApi.enter({ ...ask, employeeCode: employee }) : leaveApi.ask(ask))}
      refresh={refresh}
      onDone={(l) => {
        toast.success(msg("hr.leave.asked", { number: l.number }));
        onAsked?.(l);
      }}
    >
      {forOthers && (
        <Field label={msg("hr.employee.one")} required>
          <EmployeeSelect value={employee} onChange={setEmployee} />
        </Field>
      )}
      <Field label={msg("hr.leave.type")} required>
        <Select value={typeCode} onChange={(e) => setType(e.target.value)}>
          <option value="">{msg("hr.leave.pickType")}</option>
          {types
            ?.filter((t) => t.isActive)
            .map((t) => (
              <option key={t.code} value={t.code}>
                {t.name}
              </option>
            ))}
        </Select>
      </Field>
      <div className="grid gap-4 sm:grid-cols-2">
        <Field label={msg("hr.leave.first")} required>
          <Input
            type="date"
            value={from}
            onChange={(e) => {
              if (!to || to === from || to < e.target.value) setTo(e.target.value);
              setFrom(e.target.value);
            }}
          />
        </Field>
        <Field label={msg("hr.leave.last")} required>
          <Input type="date" min={from} value={to} onChange={(e) => setTo(e.target.value)} />
        </Field>
      </div>
      {oneDay && (
        <div className="grid gap-4 sm:grid-cols-2">
          <Field label={msg("hr.leave.howMuch")}>
            <Select value={portion} onChange={(e) => setPortion(Number(e.target.value))}>
              {portions.map((p) => (
                <option key={p} value={p}>
                  {portionText(p)}
                </option>
              ))}
            </Select>
          </Field>
          {portion < 1 && (
            <Field label={msg("hr.leave.startTime")}>
              <Input type="time" value={startTime} onChange={(e) => setStart(e.target.value)} />
            </Field>
          )}
        </div>
      )}
      {ready && count.data && (
        <Alert>
          <p>{msg("hr.leave.takes", { days: formatNumber(count.data.days) })}</p>
          {count.data.holidays.map((h) => (
            <p key={h.date}>{msg("hr.leave.notCounted", { name: h.name, date: formatDate(h.date) })}</p>
          ))}
        </Alert>
      )}
      {ready && count.error && <Alert tone="warning">{toProblem(count.error).detail}</Alert>}
      <Field label={msg("hr.leave.reason")}>
        <Textarea rows={2} maxLength={500} value={reason} onChange={(e) => setReason(e.target.value)} />
      </Field>
    </ActionDialog>
  );
}

/** One of those who work here. */
export function EmployeeSelect(props: { value: string; onChange: (code: string) => void }) {
  const { data } = useEmployees();
  return (
    <ChoiceSelect options={data?.filter((e) => !hasLeft(e))} placeholder={msg("person.pick")} {...props} />
  );
}

const amount = (key: "entitled" | "adjusted" | "taken" | "waiting" | "left", header: string) =>
  ({
    accessorKey: key,
    header,
    meta: { numeric: true },
    cell: ({ row }) => {
      const value = row.original[key];
      return value === null ? msg("hr.leave.noLimit") : formatNumber(value);
    },
  }) satisfies Column<LeaveBalance>;

const balanceColumns: Column<LeaveBalance>[] = [
  { accessorKey: "typeName", header: msg("hr.leave.type"), meta: { primary: true } },
  amount("entitled", msg("hr.leave.entitled")),
  amount("adjusted", msg("hr.leave.adjusted")),
  amount("taken", msg("hr.leave.taken")),
  amount("waiting", msg("hr.leave.waiting")),
  amount("left", msg("hr.leave.left")),
];

export const requestColumns: Column<LeaveRequest>[] = [
  { accessorKey: "number", header: msg("ledger.col.number"), meta: { primary: true } },
  { accessorKey: "typeName", header: msg("hr.leave.type") },
  { id: "dates", accessorFn: leaveDates, header: msg("hr.leave.dates") },
  {
    accessorKey: "days",
    header: msg("hr.leave.days"),
    meta: { numeric: true },
    cell: ({ row }) => formatNumber(row.original.days),
  },
  {
    id: "status",
    accessorFn: (l) => (l.cancelledAt ? msg("hr.leave.cancelled") : l.status),
    header: msg("ledger.col.status"),
    cell: ({ row }) => <LeaveBadge leave={row.original} />,
  },
];

/** One employee's year: what is left of each kind, the leave itself, and what was changed by hand. */
export function LeaveYearView({ year }: { year: LeaveYear }) {
  const { open } = useWorkspace();
  return (
    <div className="space-y-6">
      <DataTable
        label={msg("hr.leave.balance")}
        columns={balanceColumns}
        rows={year.balances}
        rowId={(b) => b.typeCode}
        searchable={false}
        empty={<EmptyState title={msg("hr.leave.noTypes")} />}
      />
      <Section title={msg("menu.hr.leave")}>
        <DataTable
          label={msg("menu.hr.leave")}
          columns={requestColumns}
          rows={year.requests}
          rowId={(l) => l.id}
          onRowClick={(l) => open(`${paths.leave}/${l.id}`)}
          searchable={false}
          empty={<EmptyState title={msg("hr.leave.none")} />}
        />
      </Section>
      {year.adjustments.length > 0 && (
        <Section title={msg("hr.leave.adjustments")}>
          <ul className="space-y-2 text-sm">
            {year.adjustments.map((a) => (
              <li key={`${a.at} ${a.typeName}`}>
                <span className="font-medium">
                  {a.typeName} {a.days > 0 && "+"}
                  {formatNumber(a.days)}
                </span>{" "}
                {a.isCarryOver ? msg("hr.leave.carriedOver") : a.reason}
                <span className="block text-muted text-xs">
                  {a.by} · {formatDateTime(a.at)}
                </span>
              </li>
            ))}
          </ul>
        </Section>
      )}
    </div>
  );
}

/** Cancelling one's own leave before it starts, or anybody's by HR. */
export function CancelLeave({ leave }: { leave: LeaveRequest }) {
  const [asking, setAsking] = useState(false);
  const [reason, setReason] = useState("");
  return (
    <>
      <Button variant="secondary" onClick={() => setAsking(true)}>
        {msg("hr.leave.cancel")}
      </Button>
      <ActionDialog
        open={asking}
        onClose={() => setAsking(false)}
        title={msg("hr.leave.cancelOne", { number: leave.number })}
        description={msg("hr.leave.cancelBody")}
        submitLabel={msg("hr.leave.cancel")}
        danger
        action={() => leaveApi.cancel(leave.id, orNull(reason))}
        refresh={refresh}
        onDone={() => toast.success(msg("hr.leave.cancelDone", { number: leave.number }))}
      >
        <Field label={msg("approval.reason")}>
          <Textarea rows={2} maxLength={500} value={reason} onChange={(e) => setReason(e.target.value)} />
        </Field>
      </ActionDialog>
    </>
  );
}
