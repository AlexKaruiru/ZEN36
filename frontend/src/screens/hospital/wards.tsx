"use client";

import { Plus } from "lucide-react";
import { useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { QueryState } from "@/components/query-state";
import {
  Button,
  type Column,
  Combobox,
  DataTable,
  EmptyState,
  Field,
  PageHeader,
  Tabs,
} from "@/components/ui";
import { useCan, useWorkspace } from "@/components/workspace/workspace";
import type { Inpatient, QueueEntry, Ward } from "@/lib/api/hospital/hospital";
import { formatDateTime, formatNumber } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { useInpatients, useQueue, useWards, visitPath } from "./shared";
import { BedDialog, DischargeDialog } from "./visit-dialogs";

export default function WardsScreen() {
  const canAdmit = useCan("hms.wards");
  const [admitting, setAdmitting] = useState(false);
  const [chosen, setChosen] = useState<QueueEntry | null>(null);
  return (
    <>
      <PageHeader
        title={msg("menu.hms.wards")}
        description={msg("hospital.wards.intro")}
        actions={
          canAdmit && (
            <Button onClick={() => setAdmitting(true)}>
              <Plus aria-hidden />
              {msg("hospital.admit")}
            </Button>
          )
        }
      />
      <Tabs
        tabs={[
          { id: "patients", label: msg("hospital.inBed"), content: <Patients canAdmit={canAdmit} /> },
          { id: "wards", label: msg("menu.hms.wards"), content: <Wards /> },
        ]}
      />
      {admitting && (
        <WhoDialog
          onClose={() => setAdmitting(false)}
          onChosen={(q) => {
            setAdmitting(false);
            setChosen(q);
          }}
        />
      )}
      {chosen && (
        <BedDialog visit={chosen} gender={chosen.gender} inBed={false} onClose={() => setChosen(null)} />
      )}
    </>
  );
}

/** Somebody at a visit now who has no bed yet; the bed is the next question. */
function WhoDialog({ onClose, onChosen }: { onClose: () => void; onChosen: (visit: QueueEntry) => void }) {
  const { data: queue } = useQueue();
  const [visitNo, setVisitNo] = useState("");
  const waiting = queue?.filter((q) => !q.inBed && q.stage !== "Billing");
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("hospital.admit.who")}
      description={msg("hospital.admit.whoBody")}
      submitLabel={msg("hospital.next")}
      action={async () => waiting?.find((q) => q.visitNo === visitNo)}
      onDone={(q) => q && onChosen(q)}
    >
      <Field label={msg("hospital.patient")} required>
        <Combobox
          options={(waiting ?? []).map((q) => ({
            value: q.visitNo,
            label: q.patientName,
            hint: q.patientNo,
          }))}
          placeholder={msg(queue ? "hospital.pickPatient" : "common.loading")}
          value={visitNo}
          onChange={setVisitNo}
        />
      </Field>
    </ActionDialog>
  );
}

const patientColumns: Column<Inpatient>[] = [
  { accessorKey: "patientName", header: msg("hospital.patient"), meta: { primary: true } },
  { accessorKey: "patientNo", header: msg("hospital.patientNo") },
  { accessorKey: "wardName", header: msg("hospital.ward") },
  { accessorKey: "bedNo", header: msg("hospital.bed") },
  {
    accessorKey: "admittedAt",
    header: msg("hospital.admitted"),
    cell: ({ row }) => formatDateTime(row.original.admittedAt),
  },
  {
    accessorKey: "nights",
    header: msg("hospital.nights"),
    meta: { numeric: true },
    cell: ({ row }) => formatNumber(row.original.nights),
  },
];

function Patients({ canAdmit }: { canAdmit: boolean }) {
  const { open } = useWorkspace();
  const inpatients = useInpatients();
  const [dialog, setDialog] = useState<{ patient: Inpatient; what: "bed" | "discharge" } | null>(null);
  const button = (patient: Inpatient, what: "bed" | "discharge") => (
    <Button
      variant="ghost"
      size="sm"
      aria-label={msg(what === "bed" ? "hospital.bed.changeTitle" : "hospital.discharge.title", {
        name: patient.patientName,
      })}
      onClick={(e) => {
        e.stopPropagation();
        setDialog({ patient, what });
      }}
    >
      {msg(what === "bed" ? "hospital.bed.change" : "hospital.discharge")}
    </Button>
  );
  const actions: Column<Inpatient> = {
    id: "actions",
    header: msg("common.action"),
    enableSorting: false,
    cell: ({ row: { original: p } }) => (
      <span className="flex gap-1">
        {button(p, "bed")}
        {button(p, "discharge")}
      </span>
    ),
  };
  return (
    <QueryState query={inpatients}>
      {(all) => (
        <>
          <DataTable
            label={msg("hospital.inBed")}
            columns={canAdmit ? [...patientColumns, actions] : patientColumns}
            rows={all}
            rowId={(p) => p.visitNo}
            onRowClick={(p) => open(visitPath(p.visitNo))}
            empty={<EmptyState title={msg("hospital.inBed.empty")} />}
          />
          {dialog?.what === "bed" && (
            <BedDialog
              visit={dialog.patient}
              gender={dialog.patient.gender}
              inBed
              onClose={() => setDialog(null)}
            />
          )}
          {dialog?.what === "discharge" && (
            <DischargeDialog
              visit={dialog.patient}
              pendingOrders={dialog.patient.pendingOrders}
              onClose={() => setDialog(null)}
            />
          )}
        </>
      )}
    </QueryState>
  );
}

export const forText = (gender: string | null | undefined) =>
  msg(gender === "F" ? "hospital.for.F" : gender === "M" ? "hospital.for.M" : "hospital.for.all");

export const wardColumns: Column<Ward>[] = [
  { accessorKey: "name", header: msg("ledger.col.name"), meta: { primary: true } },
  { accessorKey: "code", header: msg("ledger.col.code") },
  { id: "for", accessorFn: (w) => forText(w.gender), header: msg("hospital.for") },
  { accessorKey: "bedCount", header: msg("hospital.beds"), meta: { numeric: true } },
  { accessorKey: "occupied", header: msg("hospital.beds.taken"), meta: { numeric: true } },
  { accessorKey: "free", header: msg("hospital.beds.free"), meta: { numeric: true } },
];

function Wards() {
  const wards = useWards();
  return (
    <QueryState query={wards}>
      {(all) => (
        <DataTable
          label={msg("menu.hms.wards")}
          columns={wardColumns}
          rows={all}
          rowId={(w) => w.code}
          empty={<EmptyState title={msg("hospital.wards.empty")} />}
        />
      )}
    </QueryState>
  );
}
