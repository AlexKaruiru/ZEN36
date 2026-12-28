"use client";

import type { QueryKey } from "@tanstack/react-query";
import { Plus } from "lucide-react";
import { type ReactNode, useState } from "react";
import { msg } from "@/lib/i18n/msg";
import { ActionDialog } from "./action-dialog";
import { Button, type Column, DataTable, EmptyState } from "./ui";

/** A short list of set-up records: change a row in a dialog, remove it, and a button to add one. */
export function SetupList<T>({
  label,
  columns,
  rows,
  rowId,
  name,
  addLabel = msg("common.add"),
  empty,
  form,
  canAdd = true,
  add = form && canAdd ? (onClose) => form(undefined, onClose) : undefined,
  remove,
  toolbar,
  readOnly,
}: {
  label: string;
  columns: Column<T>[];
  rows: T[];
  rowId: (row: T) => string;
  /** In "Edit Teller" and "Remove Teller?". */
  name: (row: T) => string;
  addLabel?: string;
  empty: string;
  /** The dialog; nothing given: a new one. Leave out when a record cannot be changed. */
  form?: (row: T | undefined, onClose: () => void) => ReactNode;
  /** False: a fixed list, its rows can only be changed. */
  canAdd?: boolean;
  /** The dialog for a new one where `form` is left out. */
  add?: (onClose: () => void) => ReactNode;
  remove?: { effect: string; action: (row: T) => Promise<unknown>; refresh: QueryKey[] };
  toolbar?: ReactNode;
  readOnly?: boolean;
}) {
  const [editing, setEditing] = useState<T | "new" | null>(null);
  const [removing, setRemoving] = useState<T | null>(null);
  const close = () => setEditing(null);
  const actions: Column<T> = {
    id: "actions",
    header: msg("common.action"),
    enableSorting: false,
    cell: ({ row: { original: row } }) => (
      <span className="flex gap-1">
        {form && (
          <Button
            variant="ghost"
            size="sm"
            aria-label={msg("party.edit", { name: name(row) })}
            onClick={() => setEditing(row)}
          >
            {msg("common.edit")}
          </Button>
        )}
        {remove && (
          <Button
            variant="ghost"
            size="sm"
            aria-label={msg("common.removeOne", { name: name(row) })}
            onClick={() => setRemoving(row)}
          >
            {msg("common.remove")}
          </Button>
        )}
      </span>
    ),
  };
  return (
    <>
      <DataTable
        label={label}
        columns={readOnly || !(form || remove) ? columns : [...columns, actions]}
        rows={rows}
        rowId={rowId}
        toolbar={
          <>
            {toolbar}
            {add && !readOnly && (
              <Button onClick={() => setEditing("new")}>
                <Plus aria-hidden />
                {addLabel}
              </Button>
            )}
          </>
        }
        empty={<EmptyState title={empty} />}
      />
      {editing === "new" ? add?.(close) : editing && form?.(editing, close)}
      {removing && remove && (
        <ActionDialog
          open
          onClose={() => setRemoving(null)}
          title={msg("common.removeOne", { name: name(removing) })}
          description={remove.effect}
          submitLabel={msg("common.remove")}
          danger
          action={() => remove.action(removing)}
          refresh={remove.refresh}
        />
      )}
    </>
  );
}
