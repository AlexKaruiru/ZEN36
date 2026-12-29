import type { ReactNode } from "react";
import { cn } from "@/lib/cn";
import { addDays, endOfMonth, formatDate } from "@/lib/format";
import type { Tone } from "./badge";
import { Card } from "./card";

export interface GridCell {
  /** One or two letters. */
  text: string;
  /** The same in full, for the pointer and for screen readers. */
  title: string;
  tone: Tone;
}

const tones: Record<Tone, string> = {
  neutral: "text-muted",
  primary: "bg-primary-soft text-on-primary-soft",
  success: "bg-success-soft text-success",
  warning: "bg-warning-soft text-warning",
  danger: "bg-danger-soft text-danger",
};
const weekday = new Intl.DateTimeFormat("en-KE", { weekday: "narrow", timeZone: "UTC" });

/** People down, the days of a month across, a coloured letter in each: attendance, who is away, bookings. */
export function MonthGrid({
  label,
  first,
  month,
  rows,
}: {
  label: string;
  /** Heading above the names. */
  first: string;
  /** Its first day: "2026-12-01". */
  month: string;
  rows: {
    id: string;
    name: ReactNode;
    /** By day ("2026-12-24"); a day left out stays empty. */
    cells: Record<string, GridCell | undefined>;
    onCell?: (day: string) => void;
  }[];
}) {
  const days = Array.from({ length: Number(endOfMonth(month).slice(8)) }, (_, i) => addDays(month, i));
  const names = "sticky left-0 z-10 min-w-32 max-w-48 bg-surface px-3 py-1 text-left font-normal sm:px-5";
  const box = "flex size-7 items-center justify-center rounded text-xs";
  return (
    <Card className="relative overflow-x-auto py-2">
      <table className="border-separate border-spacing-0.5 text-sm" aria-label={label}>
        <thead className="text-muted">
          <tr>
            <th scope="col" className={names}>
              {first}
            </th>
            {days.map((d) => (
              <th key={d} scope="col" aria-label={formatDate(d)} className="min-w-7 font-normal text-xs">
                {weekday.format(new Date(`${d}T00:00:00Z`))}
                <span className="block tabular-nums">{Number(d.slice(8))}</span>
              </th>
            ))}
          </tr>
        </thead>
        <tbody>
          {rows.map((r) => (
            <tr key={r.id}>
              <th scope="row" className={cn(names, "break-words")}>
                {r.name}
              </th>
              {days.map((d) => {
                const cell = r.cells[d];
                if (!cell) return <td key={d} />;
                const look = cn(box, tones[cell.tone]);
                return (
                  <td key={d} title={cell.title}>
                    {r.onCell ? (
                      <button
                        type="button"
                        aria-label={`${formatDate(d)}: ${cell.title}`}
                        className={cn(look, "cursor-pointer hover:ring-1 hover:ring-primary")}
                        onClick={() => r.onCell?.(d)}
                      >
                        {cell.text}
                      </button>
                    ) : (
                      <span className={look}>
                        <span aria-hidden>{cell.text}</span>
                        <span className="sr-only">{cell.title}</span>
                      </span>
                    )}
                  </td>
                );
              })}
            </tr>
          ))}
        </tbody>
      </table>
    </Card>
  );
}
