"use client";

import { useQuery, useQueryClient } from "@tanstack/react-query";
import { LogIn, LogOut } from "lucide-react";
import { useSearchParams } from "next/navigation";
import { useState } from "react";
import { ProblemMessage } from "@/components/problem-message";
import {
  Alert,
  Button,
  Card,
  CardBody,
  type Column,
  DataTable,
  EmptyState,
  Field,
  Input,
  MonthInput,
  PageHeader,
  Section,
  Segmented,
  toast,
} from "@/components/ui";
import {
  type AttendanceDay,
  attendanceApi,
  type ClockDirection,
  type MyAttendance,
} from "@/lib/api/hr/attendance";
import { toProblem } from "@/lib/api/problem";
import type { ProblemDetails } from "@/lib/api/types";
import { formatDate, formatDateTime, formatNumber, formatTime, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { whereAmI } from "@/lib/location";
import { orNull } from "@/lib/text";
import { DayBadge, statusText, timeOrNone, waysText } from "./attendance-parts";
import { LinkedQuery } from "./shared";

export default function MyAttendanceScreen() {
  const [month, setMonth] = useState(`${today().slice(0, 7)}-01`);
  const mine = useQuery({
    queryKey: ["hr", "my-attendance", month],
    queryFn: () => attendanceApi.mine(month),
    enabled: Boolean(month),
    placeholderData: (before) => before,
  });
  return (
    <>
      <PageHeader title={msg("menu.hr.my_attendance")} description={msg("hr.myAttendance.intro")} />
      <LinkedQuery query={mine}>
        {(m) => (
          <div className="space-y-6">
            <ClockCard mine={m} />
            <Section title={msg("hr.myAttendance.month")}>
              <DataTable
                label={msg("hr.myAttendance.month")}
                columns={dayColumns}
                rows={m.days.filter((d) => d.status !== "NotEmployed" && d.day <= today()).reverse()}
                rowId={(d) => d.day}
                searchable={false}
                preview
                pageSize={31}
                toolbar={
                  <div className="w-64">
                    <MonthInput value={month} onChange={setMonth} />
                  </div>
                }
                empty={<EmptyState title={msg("hr.myAttendance.empty")} />}
              />
            </Section>
          </div>
        )}
      </LinkedQuery>
    </>
  );
}

const dayColumns: Column<AttendanceDay>[] = [
  {
    accessorKey: "day",
    header: msg("desk.closedDay.date"),
    meta: { primary: true },
    cell: ({ row }) => formatDate(row.original.day),
  },
  {
    id: "status",
    accessorFn: statusText,
    header: msg("ledger.col.status"),
    cell: ({ row }) => <DayBadge day={row.original} />,
  },
  { id: "in", accessorFn: (d) => timeOrNone(d.firstIn), header: msg("hr.firstIn") },
  { id: "out", accessorFn: (d) => timeOrNone(d.lastOut), header: msg("hr.lastOut") },
  {
    accessorKey: "hours",
    header: msg("hr.hours"),
    meta: { numeric: true },
    cell: ({ row }) => (row.original.hours ? formatNumber(row.original.hours) : ""),
  },
  { id: "ways", accessorFn: waysText, header: msg("hr.way") },
  { accessorKey: "note", header: msg("ledger.col.memo") },
];

type Way = "location" | "code" | "plain";
const failed = (title: string): ProblemDetails => ({ title, status: 0 }) as ProblemDetails;

/** In and out, by the ways this client has switched on. The code of a scanned screen comes in the address. */
function ClockCard({ mine }: { mine: MyAttendance }) {
  const queries = useQueryClient();
  const search = useSearchParams();
  const scanned = { place: search?.get("place") ?? "", code: search?.get("code") ?? "" };
  const isScanned = Boolean(scanned.place && scanned.code) && mine.methods.includes("Scan");
  const ways: Way[] = [
    ...(mine.methods.some((m) => m === "AtPlace" || m === "Remote") ? (["location"] as const) : []),
    ...(mine.methods.includes("Scan") ? (["code"] as const) : []),
    ...(mine.methods.includes("App") ? (["plain"] as const) : []),
  ];
  const [chosen, setWay] = useState<Way | null>(null);
  const way = isScanned ? "code" : (chosen ?? ways[0]);
  const [typed, setTyped] = useState({ place: "", code: "" });
  const [note, setNote] = useState("");
  const [busy, setBusy] = useState<ClockDirection | null>(null);
  const [problem, setProblem] = useState<ProblemDetails | null>(null);
  const from = isScanned ? scanned : typed;

  const send = async (direction: ClockDirection) => {
    const plain = { direction, note: orNull(note) };
    if (way === "plain") return attendanceApi.clock(plain);
    if (way === "location") return attendanceApi.clock({ ...plain, ...(await whereAmI()) });
    const coded = { ...plain, placeCode: from.place.trim(), code: from.code.trim() };
    try {
      return await attendanceApi.clock(coded);
    } catch (error) {
      // Only some places want the location too: asked for then, not before.
      if (toProblem(error).code !== "hr.location_needed") throw error;
      return attendanceApi.clock({ ...coded, ...(await whereAmI()) });
    }
  };
  const clock = async (direction: ClockDirection) => {
    setBusy(direction);
    setProblem(null);
    try {
      const done = await send(direction);
      toast.success(msg(`hr.clocked.${direction}`, { time: formatTime(done.at) }));
      setNote("");
      setTyped({ place: "", code: "" });
      if (isScanned) window.history.replaceState(null, "", window.location.pathname);
    } catch (error) {
      setProblem(error instanceof Error && error.name === "Error" ? failed(error.message) : toProblem(error));
    }
    setBusy(null);
    await queries.invalidateQueries({ queryKey: ["hr"] });
  };

  return (
    <Card>
      <CardBody className="space-y-4">
        <p className="font-medium text-lg">
          {mine.clockedIn && mine.since
            ? msg("hr.clock.inSince", {
                time:
                  today(new Date(mine.since)) === today()
                    ? formatTime(mine.since)
                    : formatDateTime(mine.since),
              })
            : msg("hr.clock.isOut")}
        </p>
        {way === undefined ? (
          <Alert>{msg("hr.clock.elsewhere")}</Alert>
        ) : (
          <>
            {isScanned && <Alert tone="success">{msg("hr.clock.scanned", { place: scanned.place })}</Alert>}
            {!isScanned && ways.length > 1 && (
              <Segmented
                label={msg("hr.way")}
                options={ways.map((w) => ({ value: w, label: msg(`hr.clock.way.${w}`) }))}
                value={way}
                onChange={setWay}
              />
            )}
            {!isScanned && way === "code" && (
              <div className="grid max-w-lg gap-4 sm:grid-cols-2" data-unsaved-ignore>
                <Field label={msg("hr.place.code")} hint={msg("hr.clock.codeHint")}>
                  <Input
                    autoCapitalize="characters"
                    value={typed.place}
                    onChange={(e) => setTyped({ ...typed, place: e.target.value })}
                  />
                </Field>
                <Field label={msg("hr.clock.code")}>
                  <Input
                    autoCapitalize="characters"
                    autoComplete="off"
                    maxLength={8}
                    value={typed.code}
                    onChange={(e) => setTyped({ ...typed, code: e.target.value })}
                  />
                </Field>
              </div>
            )}
            {way === "location" && <p className="text-muted text-sm">{msg("hr.clock.locationHint")}</p>}
            <Field label={msg("hr.clock.note")} className="max-w-lg">
              <Input value={note} maxLength={300} onChange={(e) => setNote(e.target.value)} />
            </Field>
            <ProblemMessage problem={problem} />
            <div className="flex flex-wrap gap-3">
              {(["In", "Out"] as const).map((direction) => (
                <Button
                  key={direction}
                  size="lg"
                  variant={(direction === "Out") === mine.clockedIn ? "primary" : "secondary"}
                  disabled={
                    busy !== null ||
                    (direction === "Out") !== mine.clockedIn ||
                    (way === "code" && !(from.place.trim() && from.code.trim()))
                  }
                  loading={busy === direction}
                  onClick={() => clock(direction)}
                >
                  {direction === "In" ? <LogIn aria-hidden /> : <LogOut aria-hidden />}
                  {msg(`hr.clock.do.${direction}`)}
                </Button>
              ))}
            </div>
          </>
        )}
      </CardBody>
    </Card>
  );
}
