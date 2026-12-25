"use client";

import { useQuery } from "@tanstack/react-query";
import { useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { QueryState } from "@/components/query-state";
import {
  Badge,
  Button,
  Checkbox,
  type Column,
  DataTable,
  EmptyState,
  Field,
  PageHeader,
  Segmented,
  Textarea,
} from "@/components/ui";
import { useCan, useWorkspace } from "@/components/workspace/workspace";
import { hospitalApi, type Work } from "@/lib/api/hospital/hospital";
import { formatDateTime, formatNumber } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { same } from "@/lib/text";
import { live, refresh } from "./shared";
import { OrderBadge, ResultText } from "./visit";

export const useWorklist = (department: "Laboratory" | "Imaging" | "Pharmacy") =>
  useQuery({
    queryKey: ["hospital", "worklist", department],
    queryFn: () => hospitalApi.worklist(department),
    ...live,
  });

/** Who and what: the same first columns wherever orders wait. */
export const workColumns: Column<Work>[] = [
  { accessorKey: "patientName", header: msg("hospital.patient"), meta: { primary: true } },
  { accessorKey: "patientNo", header: msg("hospital.patientNo") },
  { accessorKey: "serviceName", header: msg("hospital.service") },
  { accessorKey: "instructions", header: msg("hospital.instructions") },
  {
    accessorKey: "orderedAt",
    header: msg("doc.ordered"),
    cell: ({ row }) => formatDateTime(row.original.orderedAt),
  },
];

export default function LabScreen() {
  const [department, setDepartment] = useState<"Laboratory" | "Imaging">("Laboratory");
  const { userName } = useWorkspace();
  const canEnter = useCan("hms.lab");
  const canConfirm = useCan("hms.lab.verify");
  const work = useWorklist(department);
  const [dialog, setDialog] = useState<{ work: Work; what: "result" | "confirm" } | null>(null);
  const close = () => setDialog(null);
  const button = (w: Work, what: "result" | "confirm") => (
    <Button
      variant="ghost"
      size="sm"
      aria-label={msg(`hospital.${what}.title`, { service: w.serviceName, name: w.patientName })}
      onClick={() => setDialog({ work: w, what })}
    >
      {msg(
        what === "confirm"
          ? "hospital.confirm"
          : w.status === "Resulted"
            ? "hospital.result.change"
            : "hospital.result.enter",
      )}
    </Button>
  );
  const columns: Column<Work>[] = [
    ...workColumns,
    {
      id: "status",
      accessorFn: (w) => msg(`hospital.order.${w.status}`),
      header: msg("ledger.col.status"),
      cell: ({ row }) => <OrderBadge status={row.original.status} />,
    },
    {
      accessorKey: "result",
      header: msg("hospital.result"),
      cell: ({ row }) => <ResultText {...row.original} />,
    },
    {
      id: "actions",
      header: msg("common.action"),
      enableSorting: false,
      cell: ({ row: { original: w } }) => (
        <span className="flex flex-wrap items-center gap-1">
          {canEnter && button(w, "result")}
          {canConfirm &&
            w.status === "Resulted" &&
            (same(w.resultBy, userName) ? (
              <span className="text-muted text-xs">{msg("hospital.confirm.other")}</span>
            ) : (
              button(w, "confirm")
            ))}
        </span>
      ),
    },
  ];
  return (
    <>
      <PageHeader title={msg("menu.hms.lab")} description={msg("hospital.lab.intro")} />
      <QueryState query={work}>
        {(all) => (
          <DataTable
            label={msg(`hospital.department.${department}`)}
            columns={canEnter || canConfirm ? columns : columns.slice(0, -1)}
            rows={all}
            rowId={(w) => w.orderId}
            toolbar={
              <Segmented
                label={msg("hospital.department")}
                value={department}
                onChange={setDepartment}
                options={[
                  { value: "Laboratory", label: msg("hospital.department.Laboratory") },
                  { value: "Imaging", label: msg("hospital.department.Imaging") },
                ]}
              />
            }
            empty={<EmptyState title={msg("hospital.lab.empty")} />}
          />
        )}
      </QueryState>
      {dialog?.what === "result" && <ResultDialog work={dialog.work} onClose={close} />}
      {dialog?.what === "confirm" && <ConfirmDialog work={dialog.work} onClose={close} />}
    </>
  );
}

function ResultDialog({ work, onClose }: { work: Work; onClose: () => void }) {
  const [result, setResult] = useState(work.result ?? "");
  const [abnormal, setAbnormal] = useState(work.abnormal ?? false);
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("hospital.result.title", { service: work.serviceName, name: work.patientName })}
      description={work.instructions}
      submitLabel={msg("common.save")}
      action={() => hospitalApi.enterResult(work.orderId, { result, abnormal })}
      refresh={refresh}
    >
      <Field label={msg("hospital.result")} required hint={msg("hospital.result.hint")}>
        <Textarea rows={6} maxLength={4000} value={result} onChange={(e) => setResult(e.target.value)} />
      </Field>
      <Checkbox
        label={msg("hospital.result.abnormal")}
        checked={abnormal}
        onCheckedChange={(on) => setAbnormal(on === true)}
      />
    </ActionDialog>
  );
}

function ConfirmDialog({ work, onClose }: { work: Work; onClose: () => void }) {
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("hospital.confirm.title", { service: work.serviceName, name: work.patientName })}
      description={msg("hospital.confirm.body", { user: work.resultBy ?? "" })}
      submitLabel={msg("hospital.confirm")}
      action={() => hospitalApi.verify(work.orderId)}
      refresh={refresh}
    >
      <div className="rounded-md border border-line p-3 text-sm">
        {work.abnormal && <Badge tone="danger">{msg("hospital.abnormal")}</Badge>}
        <p className="whitespace-pre-wrap break-words">{work.result}</p>
      </div>
    </ActionDialog>
  );
}

export const quantityColumn: Column<Work> = {
  accessorKey: "quantity",
  header: msg("doc.quantity"),
  meta: { numeric: true },
  cell: ({ row }) => formatNumber(row.original.quantity),
};
