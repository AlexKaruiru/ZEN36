"use client";

import { useQuery } from "@tanstack/react-query";
import { useState } from "react";
import { QueryState } from "@/components/query-state";
import { SetupList } from "@/components/setup-list";
import { Button, type Column, DataTable, EmptyState, PageHeader, Tabs } from "@/components/ui";
import { useCan, useWorkspace } from "@/components/workspace/workspace";
import { type ClearanceCheck, type LeavingRow, leavingApi } from "@/lib/api/hr/leaving";
import { formatDate, formatMonth } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { CheckDialog, LeavingBadge, NoticeDialog, useLeavingSetup } from "./leaving-parts";
import { paths, refresh } from "./shared";

const columns: Column<LeavingRow>[] = [
  { accessorKey: "employeeName", header: msg("hr.employee.one"), meta: { primary: true } },
  { accessorKey: "number", header: msg("ledger.col.number") },
  {
    id: "reason",
    accessorFn: (l) => msg(`hr.leaving.reason.${l.reason}`),
    header: msg("hr.leaving.reason"),
  },
  { accessorKey: "lastDay", header: msg("hr.lastDay"), cell: ({ row }) => formatDate(row.original.lastDay) },
  {
    id: "hold",
    accessorFn: (l) => (l.holdFrom ? formatMonth(l.holdFrom) : ""),
    header: msg("hr.leaving.holdFrom"),
  },
  { accessorKey: "open", header: msg("hr.clearance.open"), meta: { numeric: true } },
  {
    id: "state",
    accessorFn: (l) => msg(`hr.leaving.state.${l.state}`),
    header: msg("ledger.col.status"),
    cell: ({ row }) => <LeavingBadge state={row.original.state} />,
  },
];

export default function LeavingListScreen() {
  const manages = useCan("hr.leaving.manage");
  const [entering, setEntering] = useState(false);
  return (
    <>
      <PageHeader
        title={msg("menu.hr.leaving")}
        description={msg("hr.leaving.intro")}
        actions={manages && <Button onClick={() => setEntering(true)}>{msg("hr.leaving.enter")}</Button>}
      />
      <Tabs
        tabs={[
          { id: "people", label: msg("hr.leaving.people"), content: <People /> },
          ...(manages ? [{ id: "checks", label: msg("hr.clearance.list"), content: <Checks /> }] : []),
        ]}
      />
      {entering && <NoticeDialog onClose={() => setEntering(false)} />}
    </>
  );
}

function People() {
  const { open } = useWorkspace();
  const list = useQuery({ queryKey: ["hr", "leaving"], queryFn: leavingApi.list });
  return (
    <QueryState query={list}>
      {(rows) => (
        <DataTable
          label={msg("hr.leaving.people")}
          columns={columns}
          rows={rows}
          rowId={(l) => l.id}
          onRowClick={(l) => open(`${paths.leaving}/${l.id}`)}
          empty={<EmptyState title={msg("hr.leaving.none")} />}
        />
      )}
    </QueryState>
  );
}

type Line = ClearanceCheck & { at: number };

const checkColumns: Column<Line>[] = [
  { accessorKey: "name", header: msg("hr.clearance.name"), meta: { primary: true } },
  { accessorKey: "area", header: msg("hr.clearance.area") },
];

/** What everybody who leaves has to give back or settle. */
function Checks() {
  const setup = useLeavingSetup();
  return (
    <QueryState query={setup}>
      {({ checks }) => {
        const but = (at: number) => checks.filter((_, i) => i !== at);
        return (
          <div className="space-y-4">
            <p className="max-w-3xl text-muted text-sm">{msg("hr.clearance.listBody")}</p>
            <SetupList<Line>
              label={msg("hr.clearance.list")}
              columns={checkColumns}
              rows={checks.map((c, at) => ({ ...c, at }))}
              rowId={(c) => String(c.at)}
              name={(c) => c.name}
              addLabel={msg("hr.clearance.add")}
              empty={msg("hr.clearance.none")}
              form={(c, onClose) => (
                <CheckDialog
                  check={c}
                  title={c ? msg("party.edit", { name: c.name }) : msg("hr.clearance.add")}
                  save={(made) =>
                    leavingApi.setChecks(
                      c ? checks.map((old, i) => (i === c.at ? made : old)) : [...checks, made],
                    )
                  }
                  onClose={onClose}
                />
              )}
              remove={{
                effect: msg("hr.clearance.removeBody"),
                action: (c) => leavingApi.setChecks(but(c.at)),
                refresh,
              }}
            />
          </div>
        );
      }}
    </QueryState>
  );
}
