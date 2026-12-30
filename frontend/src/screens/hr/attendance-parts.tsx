import { Badge, type GridCell, type Tone } from "@/components/ui";
import type { AttendanceDay, ClockEvent, DayStatus } from "@/lib/api/hr/attendance";
import { formatNumber, formatTime } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";

const tones: Record<DayStatus, Tone> = {
  Present: "success",
  Late: "warning",
  Absent: "danger",
  Excused: "primary",
  OnLeave: "primary",
  Holiday: "neutral",
  RestDay: "neutral",
  Expected: "neutral",
  NotEmployed: "neutral",
  NotKept: "neutral",
  Suspended: "warning",
};

export const statusText = (d: AttendanceDay) =>
  d.leaveDays > 0 && d.leaveDays < 1
    ? msg("hr.day.withLeave", { status: msg(`hr.day.${d.status}`), days: formatNumber(d.leaveDays) })
    : msg(`hr.day.${d.status}`);

export function DayBadge({ day }: { day: AttendanceDay }) {
  return (
    <span className="inline-flex flex-wrap items-center gap-1">
      <Badge tone={tones[day.status]}>{statusText(day)}</Badge>
      {day.missingOut && <Badge tone="warning">{msg("hr.day.missingOut")}</Badge>}
    </span>
  );
}

export const timeOrNone = (at: string | null) => (at ? formatTime(at) : "");
export const waysText = (d: AttendanceDay) => d.methods.map((m) => msg(`hr.method.${m}`)).join(", ");

/** One person's month for a <MonthGrid>. */
export function cellsOf(days: AttendanceDay[]): Record<string, GridCell | undefined> {
  return Object.fromEntries(
    days
      .filter((d) => !["Expected", "NotEmployed", "NotKept"].includes(d.status))
      .map((d) => [
        d.day,
        { text: msg(`hr.dayShort.${d.status}`), title: statusText(d), tone: tones[d.status] },
      ]),
  );
}

/** "At the work place, Head office, 12 m away". */
export function eventText(e: ClockEvent): string {
  return [
    msg(`hr.method.${e.method}`),
    e.deviceName,
    e.placeName,
    e.distanceMeters !== null && msg("hr.metersAway", { meters: formatNumber(e.distanceMeters) }),
    e.accuracyMeters !== null && msg("hr.accuracy", { meters: formatNumber(e.accuracyMeters) }),
  ]
    .filter(Boolean)
    .join(", ");
}

/** The spot on a map, opened by whoever wants to look: nothing is sent to the map before that. */
export const mapUrl = (e: ClockEvent) =>
  e.latitude !== null && e.longitude !== null
    ? `https://www.openstreetmap.org/?mlat=${e.latitude}&mlon=${e.longitude}#map=17/${e.latitude}/${e.longitude}`
    : null;
