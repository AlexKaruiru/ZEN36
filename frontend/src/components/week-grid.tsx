import type { ReactNode } from "react";

/** A week as a grid: days across, times down. Scrolls sideways on phones with the times in view. */
export function WeekGrid({
  label,
  corner,
  days,
  times,
  cell,
}: {
  label: string;
  /** Heading above the times. */
  corner: string;
  days: string[];
  times: string[];
  /** Counted from 0. */
  cell: (day: number, time: number) => ReactNode;
}) {
  const side =
    "sticky left-0 z-10 border-line border-r bg-surface px-3 py-2 text-left font-medium text-muted";
  return (
    <div className="overflow-x-auto rounded-lg border border-line bg-surface">
      <table className="w-full border-separate border-spacing-0 text-sm" aria-label={label}>
        <thead>
          <tr>
            <th scope="col" className={side}>
              {corner}
            </th>
            {days.map((d) => (
              <th key={d} scope="col" className="min-w-32 px-3 py-2 text-left font-medium text-muted">
                {d}
              </th>
            ))}
          </tr>
        </thead>
        <tbody>
          {times.map((t, time) => (
            <tr key={t}>
              <th scope="row" className={`${side} border-t`}>
                {t}
              </th>
              {days.map((d, day) => (
                <td key={d} className="border-line border-t p-1 align-top">
                  {cell(day, time)}
                </td>
              ))}
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}
