"use client";

import type { QueryKey, UseQueryResult } from "@tanstack/react-query";
import { useState } from "react";
import { msg } from "@/lib/i18n/msg";
import { ActionDialog } from "./action-dialog";
import { ActiveBadge, SetActiveDialog } from "./active-status";
import { QueryState } from "./query-state";
import { Button, type Column, DataTable, EmptyState, Field, Input, PageHeader, toast } from "./ui";

export interface Coded {
  id: string;
  code: string;
  name: string;
  isActive: boolean;
}

interface CodedListProps<T extends Coded> {
  title: string;
  intro: string;
  empty: string;
  addLabel: string;
  saveLabel: string;
  /** What switching one off or on means. */
  effects: { off: string; on: string };
  query: UseQueryResult<T[]>;
  canEdit: boolean;
  create: (request: { code: string; name: string }) => Promise<T>;
  update: (code: string, request: { name: string; isActive: boolean }) => Promise<T>;
  refresh: QueryKey[];
}

type Doing<T> = { what: "add" } | { what: "edit" | "active"; record: T };

/** A whole screen for set-up records that have only a code, which never changes, and a name: warehouses, item groups. */
export function CodedList<T extends Coded>(props: CodedListProps<T>) {
  const { title, canEdit } = props;
  const [doing, setDoing] = useState<Doing<T> | null>(null);
  const columns: Column<T>[] = [
    { id: "name", accessorFn: (r) => r.name, header: msg("ledger.col.name"), meta: { primary: true } },
    { id: "code", accessorFn: (r) => r.code, header: msg("ledger.col.code") },
    {
      id: "isActive",
      accessorFn: (r) => r.isActive,
      header: msg("ledger.col.status"),
      enableGlobalFilter: false,
      cell: ({ row }) => <ActiveBadge isActive={row.original.isActive} />,
    },
  ];
  if (canEdit) {
    columns.push({
      id: "action",
      header: msg("common.action"),
      enableSorting: false,
      cell: ({ row: { original: record } }) => (
        <span className="flex flex-wrap gap-2 max-sm:justify-end">
          <Button variant="secondary" size="sm" onClick={() => setDoing({ what: "edit", record })}>
            {msg("common.edit")}
            <span className="sr-only"> {record.name}</span>
          </Button>
          <Button variant="secondary" size="sm" onClick={() => setDoing({ what: "active", record })}>
            {msg(record.isActive ? "common.deactivate" : "common.activate")}
            <span className="sr-only"> {record.name}</span>
          </Button>
        </span>
      ),
    });
  }
  const close = () => setDoing(null);
  return (
    <>
      <PageHeader
        title={title}
        description={props.intro}
        actions={canEdit && <Button onClick={() => setDoing({ what: "add" })}>{props.addLabel}</Button>}
      />
      <QueryState query={props.query}>
        {(rows) => (
          <DataTable
            label={title}
            columns={columns}
            rows={rows}
            rowId={(r) => r.id}
            searchable={rows.length > 10}
            empty={<EmptyState title={props.empty} />}
          />
        )}
      </QueryState>
      {doing?.what === "add" && <CodedDialog {...props} onClose={close} />}
      {doing?.what === "edit" && <CodedDialog {...props} record={doing.record} onClose={close} />}
      {doing?.what === "active" && (
        <SetActiveDialog
          record={doing.record}
          effect={doing.record.isActive ? props.effects.off : props.effects.on}
          action={(isActive) => props.update(doing.record.code, { name: doing.record.name, isActive })}
          refresh={props.refresh}
          onClose={close}
        />
      )}
    </>
  );
}

function CodedDialog<T extends Coded>({
  record,
  onClose,
  ...props
}: CodedListProps<T> & { record?: T; onClose: () => void }) {
  const [name, setName] = useState(record?.name ?? "");
  const [code, setCode] = useState("");
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={record ? msg("party.edit", { name: record.name }) : props.addLabel}
      submitLabel={props.saveLabel}
      action={() =>
        record
          ? props.update(record.code, { name: name.trim(), isActive: record.isActive })
          : props.create({ code: code.trim(), name: name.trim() })
      }
      refresh={props.refresh}
      onDone={(saved) => toast.success(msg("party.saved", { name: saved.name }))}
    >
      <Field label={msg("ledger.col.name")} required>
        <Input value={name} maxLength={200} onChange={(e) => setName(e.target.value)} />
      </Field>
      {!record && (
        <Field label={msg("ledger.col.code")} required hint={msg("item.codeHint")}>
          <Input value={code} maxLength={30} onChange={(e) => setCode(e.target.value.toUpperCase())} />
        </Field>
      )}
    </ActionDialog>
  );
}
