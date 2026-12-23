"use client";

import {
  type ColumnDef,
  flexRender,
  getCoreRowModel,
  getFilteredRowModel,
  getPaginationRowModel,
  getSortedRowModel,
  type RowData,
  type SortingState,
  useReactTable,
} from "@tanstack/react-table";
import { ArrowDown, ArrowUp, ChevronLeft, ChevronRight, ChevronsUpDown, Search } from "lucide-react";
import { type ReactNode, useState } from "react";
import { cn } from "@/lib/cn";
import { msg } from "@/lib/i18n/msg";
import { Button } from "./button";
import { Card } from "./card";
import { Input } from "./field";
import { EmptyState } from "./page";

declare module "@tanstack/react-table" {
  interface ColumnMeta<TData extends RowData, TValue> {
    /** Amounts: right-aligned with equal-width digits. */
    numeric?: boolean;
    /** On phones each row is a card; this column is its heading. */
    primary?: boolean;
  }
}

export type Column<T> = ColumnDef<T, unknown> & { header: string };

interface DataTableProps<T> {
  /** For screen readers: what the table lists. */
  label: string;
  columns: Column<T>[];
  rows: T[];
  rowId: (row: T) => string;
  /** Opens a row. Give one column meta.primary: it becomes the button keyboard users press. */
  onRowClick?: (row: T) => void;
  searchable?: boolean;
  /** Filters or buttons next to the search box. */
  toolbar?: ReactNode;
  empty?: ReactNode;
  pageSize?: number;
}

/** Search, sorting and pages in the browser. A table on wide screens; on phones each row becomes a card. */
export function DataTable<T>({
  label,
  columns,
  rows,
  rowId,
  onRowClick,
  searchable = true,
  toolbar,
  empty,
  pageSize = 25,
}: DataTableProps<T>) {
  const [sorting, setSorting] = useState<SortingState>([]);
  const [search, setSearch] = useState("");
  const table = useReactTable({
    data: rows,
    columns,
    getRowId: rowId,
    state: { sorting, globalFilter: search },
    onSortingChange: setSorting,
    onGlobalFilterChange: setSearch,
    globalFilterFn: "includesString",
    initialState: { pagination: { pageSize } },
    getCoreRowModel: getCoreRowModel(),
    getSortedRowModel: getSortedRowModel(),
    getFilteredRowModel: getFilteredRowModel(),
    getPaginationRowModel: getPaginationRowModel(),
  });

  const visible = table.getRowModel().rows;
  const found = table.getFilteredRowModel().rows.length;
  const { pageIndex } = table.getState().pagination;
  const from = found === 0 ? 0 : pageIndex * pageSize + 1;

  return (
    <Card className="overflow-hidden">
      {(searchable || toolbar) && (
        <div className="flex flex-col gap-2 border-line border-b p-3 sm:flex-row sm:items-center sm:justify-between">
          {searchable && (
            <div className="relative sm:w-72">
              <Search
                className="pointer-events-none absolute top-1/2 left-3 size-4 -translate-y-1/2 text-muted"
                aria-hidden
              />
              <Input
                type="search"
                value={search}
                onChange={(e) => setSearch(e.target.value)}
                placeholder={msg("common.search")}
                aria-label={`${msg("common.search")}: ${label}`}
                className="pl-9"
              />
            </div>
          )}
          {toolbar && <div className="flex flex-wrap gap-2">{toolbar}</div>}
        </div>
      )}

      {visible.length === 0 ? (
        rows.length === 0 ? (
          (empty ?? <EmptyState title={msg("table.empty")} />)
        ) : (
          <EmptyState icon={<Search aria-hidden />} title={msg("table.noMatch", { search })} />
        )
      ) : (
        <>
          <div className="hidden overflow-x-auto md:block">
            <table className="w-full text-sm" aria-label={label}>
              <thead className="bg-subtle text-muted">
                {table.getHeaderGroups().map((group) => (
                  <tr key={group.id}>
                    {group.headers.map((header) => {
                      const sorted = header.column.getIsSorted();
                      const Icon =
                        sorted === "asc" ? ArrowUp : sorted === "desc" ? ArrowDown : ChevronsUpDown;
                      const numeric = header.column.columnDef.meta?.numeric;
                      return (
                        <th
                          key={header.id}
                          scope="col"
                          aria-sort={sorted ? (sorted === "asc" ? "ascending" : "descending") : undefined}
                          className={cn("px-4 py-2 font-medium", numeric ? "text-right" : "text-left")}
                        >
                          {header.column.getCanSort() ? (
                            <button
                              type="button"
                              onClick={header.column.getToggleSortingHandler()}
                              className={cn(
                                "inline-flex items-center gap-1 hover:text-ink",
                                sorted && "text-ink",
                              )}
                            >
                              {flexRender(header.column.columnDef.header, header.getContext())}
                              <Icon className={cn("size-3.5", !sorted && "opacity-50")} aria-hidden />
                            </button>
                          ) : (
                            flexRender(header.column.columnDef.header, header.getContext())
                          )}
                        </th>
                      );
                    })}
                  </tr>
                ))}
              </thead>
              <tbody>
                {visible.map((row) => (
                  <tr
                    key={row.id}
                    onClick={onRowClick && (() => onRowClick(row.original))}
                    className={cn("border-line border-t", onRowClick && "cursor-pointer hover:bg-subtle")}
                  >
                    {row.getVisibleCells().map((cell) => (
                      <td
                        key={cell.id}
                        className={cn(
                          "px-4 py-2.5",
                          cell.column.columnDef.meta?.numeric && "text-right tabular-nums",
                        )}
                      >
                        {onRowClick && cell.column.columnDef.meta?.primary ? (
                          <button type="button" className="text-left font-medium">
                            {flexRender(cell.column.columnDef.cell, cell.getContext())}
                          </button>
                        ) : (
                          flexRender(cell.column.columnDef.cell, cell.getContext())
                        )}
                      </td>
                    ))}
                  </tr>
                ))}
              </tbody>
            </table>
          </div>

          <ul className="divide-y divide-line md:hidden" aria-label={label}>
            {visible.map((row) => {
              const cells = row.getVisibleCells();
              const heading = cells.find((c) => c.column.columnDef.meta?.primary) ?? cells[0];
              const body = (
                <>
                  <div className="font-medium">
                    {heading && flexRender(heading.column.columnDef.cell, heading.getContext())}
                  </div>
                  <dl className="mt-1.5 grid grid-cols-[auto_1fr] gap-x-4 gap-y-1 text-sm">
                    {cells
                      .filter((c) => c !== heading)
                      .map((cell) => (
                        <div key={cell.id} className="contents">
                          <dt className="text-muted">{String(cell.column.columnDef.header)}</dt>
                          <dd
                            className={cn(
                              "min-w-0 break-words text-right",
                              cell.column.columnDef.meta?.numeric && "tabular-nums",
                            )}
                          >
                            {flexRender(cell.column.columnDef.cell, cell.getContext())}
                          </dd>
                        </div>
                      ))}
                  </dl>
                </>
              );
              return (
                <li key={row.id}>
                  {onRowClick ? (
                    <button
                      type="button"
                      onClick={() => onRowClick(row.original)}
                      className="block w-full px-4 py-3 text-left active:bg-subtle"
                    >
                      {body}
                    </button>
                  ) : (
                    <div className="px-4 py-3">{body}</div>
                  )}
                </li>
              );
            })}
          </ul>
        </>
      )}

      {found > pageSize && (
        <div className="flex items-center justify-between gap-3 border-line border-t px-4 py-2 text-muted text-sm">
          <span className="tabular-nums">
            {msg("table.range", { from, to: from + visible.length - 1, total: found })}
          </span>
          <div className="flex gap-1">
            <Button
              variant="ghost"
              size="icon"
              aria-label={msg("table.previous")}
              disabled={!table.getCanPreviousPage()}
              onClick={() => table.previousPage()}
            >
              <ChevronLeft />
            </Button>
            <Button
              variant="ghost"
              size="icon"
              aria-label={msg("table.next")}
              disabled={!table.getCanNextPage()}
              onClick={() => table.nextPage()}
            >
              <ChevronRight />
            </Button>
          </div>
        </div>
      )}
    </Card>
  );
}
