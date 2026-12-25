"use client";

import { useQuery } from "@tanstack/react-query";
import { useEffect, useState } from "react";
import { Attachments } from "@/components/documents/attachments";
import { receivables } from "@/components/ledger/trade";
import { QueryState } from "@/components/query-state";
import { SetupList } from "@/components/setup-list";
import {
  Badge,
  Button,
  Card,
  CardBody,
  type Column,
  DataTable,
  EmptyState,
  Facts,
  PageHeader,
  Section,
  TextLink,
} from "@/components/ui";
import { ScreenLink, useCan, useScreenTab, useWorkspace } from "@/components/workspace/workspace";
import { type Cover, hospitalApi, type Patient, type PatientVisit } from "@/lib/api/hospital/hospital";
import { formatDate, formatDateTime, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { CoverDialog, DeathDialog, OpenVisitDialog, PatientDialog } from "./patient-dialogs";
import { PatientBadge } from "./patients";
import { ageText, genderText, payerName, StageBadge, usePatient, usePayers, visitPath } from "./shared";

export default function PatientScreen() {
  const patient = usePatient(useScreenTab().params.no ?? "");
  return <QueryState query={patient}>{(p) => <PatientPage patient={p} />}</QueryState>;
}

function PatientPage({ patient }: { patient: Patient }) {
  const { setTitle } = useScreenTab();
  const { open } = useWorkspace();
  useEffect(() => setTitle(patient.name), [setTitle, patient.name]);
  const canManage = useCan("hms.patients.manage");
  const seesCustomer = useCan("fin.ar.view");
  const [dialog, setDialog] = useState<"edit" | "visit" | "death" | null>(null);
  const close = () => setDialog(null);
  const active = patient.status === "Active";
  return (
    <>
      <PageHeader
        title={
          <span className="flex flex-wrap items-center gap-3">
            {patient.name}
            <PatientBadge patient={patient} />
          </span>
        }
        description={patient.patientNo}
        actions={
          <>
            {canManage && active && (
              <Button variant="secondary" onClick={() => setDialog("death")}>
                {msg("hospital.death")}
              </Button>
            )}
            {canManage && (
              <Button variant="secondary" onClick={() => setDialog("edit")}>
                {msg("common.edit")}
              </Button>
            )}
            {patient.openVisitNo ? (
              <Button onClick={() => open(visitPath(patient.openVisitNo ?? ""))}>
                {msg("hospital.visit.see")}
              </Button>
            ) : (
              canManage &&
              active && <Button onClick={() => setDialog("visit")}>{msg("hospital.visit.open")}</Button>
            )}
          </>
        }
      />
      <div className="space-y-6">
        <Card>
          <CardBody>
            <Facts
              items={[
                { label: msg("hospital.gender"), value: genderText(patient.gender) },
                {
                  label: msg("hospital.birth"),
                  value:
                    patient.dateOfBirth &&
                    `${formatDate(patient.dateOfBirth)} (${ageText(patient.dateOfBirth, patient.diedOn ?? today())})`,
                },
                { label: msg("hospital.nationalId"), value: patient.nationalId },
                { label: msg("hospital.phone"), value: patient.phone },
                { label: msg("hospital.kin"), value: patient.nextOfKinName },
                { label: msg("hospital.kinPhone"), value: patient.nextOfKinPhone },
                { label: msg("hospital.death.on"), value: patient.diedOn && formatDate(patient.diedOn) },
                {
                  label: msg("hospital.account"),
                  value: seesCustomer && (
                    <TextLink asChild>
                      <ScreenLink href={`${receivables.paths.parties}/${patient.customerCode}`}>
                        {msg("hospital.account.see")}
                      </ScreenLink>
                    </TextLink>
                  ),
                },
              ]}
            />
          </CardBody>
        </Card>
        <Covers patient={patient} canManage={canManage && active} />
        <Visits no={patient.patientNo} />
        <Attachments record={{ module: "hms", recordType: "hms.patient", recordId: patient.patientNo }} />
      </div>
      {dialog === "edit" && <PatientDialog patient={patient} onClose={close} />}
      {dialog === "death" && <DeathDialog patient={patient} onClose={close} />}
      {dialog === "visit" && (
        <OpenVisitDialog patient={patient} onClose={close} onDone={(v) => open(visitPath(v.visitNo))} />
      )}
    </>
  );
}

function Covers({ patient, canManage }: { patient: Patient; canManage: boolean }) {
  const { data: payers } = usePayers();
  const columns: Column<Cover>[] = [
    {
      id: "payer",
      accessorFn: (c) => payerName(payers, c.payerCode),
      header: msg("hospital.payer"),
      meta: { primary: true },
    },
    { accessorKey: "memberNo", header: msg("hospital.memberNo") },
    {
      accessorKey: "validTo",
      header: msg("hospital.validTo"),
      cell: ({ row: { original: c } }) =>
        c.validTo && (
          <span className="flex flex-wrap items-center gap-2">
            {formatDate(c.validTo)}
            {c.validTo < today() && <Badge tone="danger">{msg("hospital.cover.over")}</Badge>}
          </span>
        ),
    },
  ];
  return (
    <Section title={msg("hospital.covers")} description={msg("hospital.covers.body")}>
      <SetupList
        label={msg("hospital.covers")}
        columns={columns}
        rows={patient.covers}
        rowId={(c) => c.payerCode}
        name={(c) => payerName(payers, c.payerCode)}
        addLabel={msg("hospital.cover.add")}
        empty={msg("hospital.covers.empty")}
        readOnly={!canManage}
        form={(cover, onClose) => <CoverDialog patient={patient} cover={cover} onClose={onClose} />}
      />
    </Section>
  );
}

function Visits({ no }: { no: string }) {
  const { open } = useWorkspace();
  const clinical = useCan("hms.clinical");
  const { data: payers } = usePayers();
  const visits = useQuery({
    queryKey: ["hospital", "visits-of", no],
    queryFn: () => hospitalApi.visitsOf(no),
  });
  const columns: Column<PatientVisit>[] = [
    { accessorKey: "visitNo", header: msg("hospital.visitNo"), meta: { primary: true } },
    {
      accessorKey: "startedAt",
      header: msg("hospital.arrived"),
      cell: ({ row }) => formatDateTime(row.original.startedAt),
    },
    ...(clinical ? [{ accessorKey: "diagnosis", header: msg("hospital.diagnosis") } as const] : []),
    { id: "type", accessorFn: (v) => msg(`hospital.type.${v.type}`), header: msg("ledger.col.type") },
    { id: "payer", accessorFn: (v) => payerName(payers, v.payerCode), header: msg("hospital.paidBy") },
    {
      id: "stage",
      accessorFn: (v) => msg(v.closedAt ? "hospital.closed" : `hospital.stage.${v.stage}`),
      header: msg("ledger.col.status"),
      cell: ({ row }) => <StageBadge stage={row.original.stage} closed={Boolean(row.original.closedAt)} />,
    },
  ];
  return (
    <Section title={msg("hospital.visits")}>
      <QueryState query={visits}>
        {(all) => (
          <DataTable
            label={msg("hospital.visits")}
            columns={columns}
            rows={all}
            rowId={(v) => v.visitNo}
            onRowClick={(v) => open(visitPath(v.visitNo))}
            searchable={false}
            preview={false}
            pageSize={10}
            empty={<EmptyState title={msg("hospital.visits.empty")} />}
          />
        )}
      </QueryState>
    </Section>
  );
}
