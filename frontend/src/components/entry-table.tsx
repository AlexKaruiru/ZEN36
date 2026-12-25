import type { ReactNode } from "react";

export interface EntryRow {
  id: string;
  name: ReactNode;
  /** Small text under the name: a number, a unit. */
  hint?: ReactNode;
  /** One per column. */
  cells: ReactNode[];
}

/** Names with something to fill in next to each: marks, a register, a count. All rows in view, no pages. */
export function EntryTable({
  label,
  first,
  columns,
  rows,
}: {
  label: string;
  /** Heading above the names. */
  first: string;
  columns: string[];
  rows: EntryRow[];
}) {
  return (
    <div className="overflow-x-auto">
      <table className="w-full text-sm" aria-label={label}>
        <thead className="bg-subtle text-left text-muted">
          <tr>
            {[first, ...columns].map((c) => (
              <th key={c} scope="col" className="px-3 py-2 font-medium sm:px-5">
                {c}
              </th>
            ))}
          </tr>
        </thead>
        <tbody>
          {rows.map((r) => (
            <tr key={r.id} className="border-line border-t">
              <th scope="row" className="px-3 py-2 text-left font-normal sm:px-5">
                {r.name}
                {r.hint && <span className="block text-muted text-xs">{r.hint}</span>}
              </th>
              {r.cells.map((cell, i) => (
                <td key={columns[i]} className="px-3 py-2 sm:px-5">
                  {cell}
                </td>
              ))}
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}
