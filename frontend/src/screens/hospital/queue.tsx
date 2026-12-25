"use client";

import { useState } from "react";
import { QueryState } from "@/components/query-state";
import { Badge, Button, type Column, DataTable, EmptyState, PageHeader, Segmented } from "@/components/ui";
import { useCan, useWorkspace } from "@/components/workspace/workspace";
import type { Payer, QueueEntry, Stage } from "@/lib/api/hospital/hospital";
import { formatDateTime, formatNumber } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { payerName, StageBadge, stages, usePayers, useQueue, visitPath } from "./shared";
import { VitalsDialog } from "./visit-dialogs";

const columnsOf = (payers: Payer[] | undefined): Column<QueueEntry>[] => [
  { accessorKey: "patientName", header: msg("hospital.patient"), meta: { primary: true } },
  { accessorKey: "patientNo", header: msg("hospital.patientNo") },
  {
    accessorKey: "startedAt",
    header: msg("hospital.arrived"),
    cell: ({ row }) => formatDateTime(row.original.startedAt),
  },
  {
    id: "stage",
    accessorFn: (q) => msg(`hospital.stage.${q.stage}`),
    header: msg("hospital.waitsFor"),
    cell: ({ row }) => <StageBadge stage={row.original.stage} />,
  },
  { id: "payer", accessorFn: (q) => payerName(payers, q.payerCode), header: msg("hospital.paidBy") },
  {
    accessorKey: "pendingOrders",
    header: msg("hospital.pending"),
    meta: { numeric: true },
    cell: ({ row }) =>
      row.original.pendingOrders > 0 && (
        <Badge tone="warning">{formatNumber(row.original.pendingOrders)}</Badge>
      ),
  },
];

export default function QueueScreen() {
  const { open } = useWorkspace();
  const canTriage = useCan("hms.triage");
  const { data: payers } = usePayers();
  const queue = useQueue();
  const [stage, setStage] = useState<Stage | "all">("all");
  const [taking, setTaking] = useState<QueueEntry | null>(null);
  const actions: Column<QueueEntry> = {
    id: "actions",
    header: msg("common.action"),
    enableSorting: false,
    cell: ({ row: { original: q } }) =>
      q.stage === "Triage" && (
        <Button
          variant="ghost"
          size="sm"
          aria-label={msg("hospital.vitals.title", { name: q.patientName })}
          onClick={(e) => {
            e.stopPropagation();
            setTaking(q);
          }}
        >
          {msg("hospital.vitals.take")}
        </Button>
      ),
  };
  return (
    <>
      <PageHeader title={msg("menu.hms.queue")} description={msg("hospital.queue.intro")} />
      <QueryState query={queue}>
        {(all) => {
          const count = (s: Stage) => all.filter((q) => q.stage === s).length;
          return (
            <>
              <div className="mb-4">
                <Segmented
                  label={msg("hospital.waitsFor")}
                  value={stage}
                  onChange={setStage}
                  options={[
                    { value: "all" as const, label: `${msg("hospital.stage.all")} ${all.length}` },
                    ...stages.map((s) => ({ value: s, label: `${msg(`hospital.stage.${s}`)} ${count(s)}` })),
                  ]}
                />
              </div>
              <DataTable
                label={msg("menu.hms.queue")}
                columns={canTriage ? [...columnsOf(payers), actions] : columnsOf(payers)}
                rows={stage === "all" ? all : all.filter((q) => q.stage === stage)}
                rowId={(q) => q.visitNo}
                onRowClick={(q) => open(visitPath(q.visitNo))}
                empty={<EmptyState title={msg("hospital.queue.empty")} />}
              />
            </>
          );
        }}
      </QueryState>
      {taking && <VitalsDialog visit={taking} onClose={() => setTaking(null)} />}
    </>
  );
}
