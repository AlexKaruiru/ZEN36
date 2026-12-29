"use client";

import { useQuery } from "@tanstack/react-query";
import { useEffect, useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { QueryState } from "@/components/query-state";
import {
  Badge,
  Button,
  Card,
  CardBody,
  EmptyState,
  Facts,
  Field,
  Input,
  PageHeader,
  Section,
  Select,
  Textarea,
  toast,
} from "@/components/ui";
import { useCan, useScreenTab } from "@/components/workspace/workspace";
import {
  type AttendanceMark,
  type AttendanceOne,
  attendanceApi,
  type ClockDirection,
  type ClockEvent,
} from "@/lib/api/hr/attendance";
import { formatDate, formatDateTime, formatNumber } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { orNull } from "@/lib/text";
import { DayBadge, eventText, mapUrl, timeOrNone } from "./attendance-parts";
import { refresh } from "./shared";

export default function AttendanceDayScreen() {
  const { params, setTitle } = useScreenTab();
  const { code = "", day = "" } = params;
  const one = useQuery({
    queryKey: ["hr", "attendance", "one", code, day],
    queryFn: () => attendanceApi.one(code, day),
  });
  const name = one.data?.employeeName;
  useEffect(() => {
    if (name) setTitle(`${name}, ${formatDate(day)}`);
  }, [setTitle, name, day]);
  return <QueryState query={one}>{(o) => <DayPage one={o} />}</QueryState>;
}

function DayPage({ one }: { one: AttendanceOne }) {
  const canManage = useCan("hr.attendance.manage");
  const [dialog, setDialog] = useState<"mark" | "add" | ClockEvent | null>(null);
  const { day } = one;
  const close = () => setDialog(null);
  return (
    <>
      <PageHeader
        title={
          <span className="flex flex-wrap items-center gap-3">
            {one.employeeName}
            <DayBadge day={day} />
          </span>
        }
        description={formatDate(day.day)}
        actions={
          canManage && (
            <>
              <Button variant="secondary" onClick={() => setDialog("add")}>
                {msg("hr.event.add")}
              </Button>
              <Button variant="secondary" onClick={() => setDialog("mark")}>
                {msg("hr.mark.set")}
              </Button>
            </>
          )
        }
      />
      <div className="space-y-6">
        <Card>
          <CardBody>
            <Facts
              items={[
                { label: msg("hr.firstIn"), value: timeOrNone(day.firstIn) },
                { label: msg("hr.lastOut"), value: timeOrNone(day.lastOut) },
                { label: msg("hr.hours"), value: day.hours > 0 && formatNumber(day.hours) },
                { label: msg("hr.leave.days"), value: day.leaveDays > 0 && formatNumber(day.leaveDays) },
                { label: msg("hr.mark.byHr"), value: day.mark && msg(`hr.day.${day.mark}`) },
                { label: msg("ledger.col.memo"), value: day.note, wide: true },
              ]}
            />
            {day.firstIn === null && !day.mark && !day.leaveDays && (
              <p className="text-muted text-sm">{msg("hr.day.nothing")}</p>
            )}
          </CardBody>
        </Card>
        <Section title={msg("hr.events")}>
          {one.events.length === 0 ? (
            <EmptyState title={msg("hr.events.empty")} />
          ) : (
            <ul className="space-y-3 text-sm" aria-label={msg("hr.events")}>
              {one.events.map((e) => (
                <Event key={e.id} event={e} onVoid={canManage ? () => setDialog(e) : undefined} />
              ))}
            </ul>
          )}
        </Section>
      </div>
      {dialog === "mark" && <MarkDialog one={one} onClose={close} />}
      {dialog === "add" && <AddDialog one={one} onClose={close} />}
      {dialog && typeof dialog === "object" && <VoidDialog event={dialog} onClose={close} />}
    </>
  );
}

function Event({ event: e, onVoid }: { event: ClockEvent; onVoid?: () => void }) {
  const map = mapUrl(e);
  return (
    <li className="flex flex-wrap items-start gap-x-4 gap-y-1">
      <span className="w-40 shrink-0 font-medium">
        {msg(`hr.clock.${e.direction}`)} · {formatDateTime(e.at)}
      </span>
      <span className="min-w-0 flex-1 break-words">
        {eventText(e)}
        {map && (
          <>
            {" · "}
            <a className="text-primary underline" href={map} target="_blank" rel="noreferrer">
              {msg("hr.event.map")}
            </a>
          </>
        )}
        {e.note && <span className="block text-muted">{e.note}</span>}
        {e.method === "Manual" && (
          <span className="block text-muted">{msg("hr.event.enteredBy", { name: e.enteredBy })}</span>
        )}
        {e.voidedAt && (
          <span className="block">
            <Badge tone="danger">{msg("hr.event.voided")}</Badge>{" "}
            {msg("hr.event.voidedBy", { name: e.voidedBy ?? "", reason: e.voidReason ?? "" })}
          </span>
        )}
      </span>
      {onVoid && !e.voidedAt && (
        <Button
          variant="ghost"
          size="sm"
          aria-label={msg("hr.event.voidOne", { time: formatDateTime(e.at) })}
          onClick={onVoid}
        >
          {msg("hr.event.void")}
        </Button>
      )}
    </li>
  );
}

const markNames: AttendanceMark[] = ["Present", "Absent", "Excused"];

function MarkDialog({ one, onClose }: { one: AttendanceOne; onClose: () => void }) {
  const [mark, setMark] = useState<AttendanceMark | "">(one.day.mark ?? "");
  const [note, setNote] = useState(one.day.note ?? "");
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("hr.mark.of", { name: one.employeeName, day: formatDate(one.day.day) })}
      description={msg("hr.mark.body")}
      submitLabel={msg("common.save")}
      action={() =>
        attendanceApi.mark(one.employeeCode, one.day.day, mark || null, mark ? orNull(note) : null)
      }
      refresh={refresh}
      onDone={() => toast.success(msg("party.saved", { name: one.employeeName }))}
    >
      <Field label={msg("ledger.col.status")}>
        <Select value={mark} onChange={(e) => setMark(e.target.value as AttendanceMark | "")}>
          <option value="">{msg("hr.mark.none")}</option>
          {markNames.map((m) => (
            <option key={m} value={m}>
              {msg(`hr.day.${m}`)}
            </option>
          ))}
        </Select>
      </Field>
      {mark && (
        <Field label={msg("approval.reason")} required={mark === "Excused"}>
          <Textarea rows={2} maxLength={300} value={note} onChange={(e) => setNote(e.target.value)} />
        </Field>
      )}
    </ActionDialog>
  );
}

function AddDialog({ one, onClose }: { one: AttendanceOne; onClose: () => void }) {
  const [direction, setDirection] = useState<ClockDirection>(one.day.missingOut ? "Out" : "In");
  const [at, setAt] = useState(`${one.day.day}T${direction === "In" ? "08:00" : "17:00"}`);
  const [note, setNote] = useState("");
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("hr.event.addOf", { name: one.employeeName })}
      submitLabel={msg("hr.event.add")}
      action={() =>
        attendanceApi.addEvent(one.employeeCode, {
          at: new Date(at).toISOString(),
          direction,
          note: note.trim(),
        })
      }
      refresh={refresh}
      onDone={() => toast.success(msg("party.saved", { name: one.employeeName }))}
    >
      <div className="grid gap-4 sm:grid-cols-2">
        <Field label={msg("hr.event.direction")}>
          <Select value={direction} onChange={(e) => setDirection(e.target.value as ClockDirection)}>
            <option value="In">{msg("hr.clock.In")}</option>
            <option value="Out">{msg("hr.clock.Out")}</option>
          </Select>
        </Field>
        <Field label={msg("hr.event.at")} required>
          <Input type="datetime-local" value={at} onChange={(e) => setAt(e.target.value)} />
        </Field>
      </div>
      <Field label={msg("approval.reason")} required>
        <Textarea rows={2} maxLength={300} value={note} onChange={(e) => setNote(e.target.value)} />
      </Field>
    </ActionDialog>
  );
}

function VoidDialog({ event, onClose }: { event: ClockEvent; onClose: () => void }) {
  const [reason, setReason] = useState("");
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("hr.event.voidOne", { time: formatDateTime(event.at) })}
      description={msg("hr.event.voidBody")}
      submitLabel={msg("hr.event.void")}
      danger
      action={() => attendanceApi.voidEvent(event.id, reason.trim())}
      refresh={refresh}
    >
      <Field label={msg("approval.reason")} required>
        <Textarea rows={2} maxLength={300} value={reason} onChange={(e) => setReason(e.target.value)} />
      </Field>
    </ActionDialog>
  );
}
