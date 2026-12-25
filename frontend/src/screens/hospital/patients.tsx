"use client";

import { Plus } from "lucide-react";
import { useState } from "react";
import { QueryState } from "@/components/query-state";
import { Badge, Button, type Column, DataTable, EmptyState, PageHeader, SearchInput } from "@/components/ui";
import { useCan, useWorkspace } from "@/components/workspace/workspace";
import type { Patient } from "@/lib/api/hospital/hospital";
import { msg } from "@/lib/i18n/msg";
import { PatientDialog } from "./patient-dialogs";
import { ageText, genderText, patientPath, usePatients } from "./shared";

/** At a visit now, or not. Someone who died stays in the list. */
export function PatientBadge({ patient }: { patient: Patient }) {
  if (patient.status === "Deceased") return <Badge>{msg("hospital.patient.Deceased")}</Badge>;
  return patient.openVisitNo ? <Badge tone="success">{msg("hospital.patient.here")}</Badge> : null;
}

const columns: Column<Patient>[] = [
  { accessorKey: "name", header: msg("ledger.col.name"), meta: { primary: true } },
  { accessorKey: "patientNo", header: msg("hospital.patientNo") },
  { id: "gender", accessorFn: (p) => genderText(p.gender), header: msg("hospital.gender") },
  {
    id: "age",
    accessorFn: (p) => (p.dateOfBirth ? ageText(p.dateOfBirth) : ""),
    header: msg("hospital.age"),
  },
  { accessorKey: "phone", header: msg("hospital.phone") },
  { accessorKey: "nationalId", header: msg("hospital.nationalId") },
  {
    id: "status",
    accessorFn: (p) =>
      p.status === "Deceased"
        ? msg("hospital.patient.Deceased")
        : p.openVisitNo
          ? msg("hospital.patient.here")
          : "",
    header: msg("ledger.col.status"),
    cell: ({ row }) => <PatientBadge patient={row.original} />,
  },
];

export default function PatientsScreen() {
  const { open } = useWorkspace();
  const canManage = useCan("hms.patients.manage");
  const [typed, setTyped] = useState("");
  const [adding, setAdding] = useState(false);
  const patients = usePatients(typed);
  return (
    <>
      <PageHeader
        title={msg("menu.hms.patients")}
        description={msg("hospital.patients.intro")}
        actions={
          canManage && (
            <Button onClick={() => setAdding(true)}>
              <Plus aria-hidden />
              {msg("hospital.register")}
            </Button>
          )
        }
      />
      <QueryState query={patients}>
        {(all) => (
          <DataTable
            label={msg("menu.hms.patients")}
            columns={columns}
            rows={all}
            rowId={(p) => p.patientNo}
            onRowClick={(p) => open(patientPath(p.patientNo))}
            searchable={false}
            preview
            toolbar={
              <SearchInput
                label={msg("menu.hms.patients")}
                placeholder={msg("hospital.patients.search")}
                value={typed}
                onChange={setTyped}
                delay={300}
              />
            }
            empty={<EmptyState title={msg(typed ? "hospital.patients.none" : "hospital.patients.empty")} />}
          />
        )}
      </QueryState>
      {adding && (
        <PatientDialog onClose={() => setAdding(false)} onDone={(p) => open(patientPath(p.patientNo))} />
      )}
    </>
  );
}
