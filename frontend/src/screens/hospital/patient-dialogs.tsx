"use client";

import { useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { Field, Input, Select } from "@/components/ui";
import { type Cover, hospitalApi, type Patient, type Visit } from "@/lib/api/hospital/hospital";
import { today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { orNull } from "@/lib/text";
import { BranchField, PaidByField, refresh, usePaidBy, usePayers } from "./shared";

/** Registers a patient, or corrects one's details. */
export function PatientDialog({
  patient,
  onClose,
  onDone,
}: {
  patient?: Patient;
  onClose: () => void;
  onDone?: (patient: Patient) => void;
}) {
  const [patientNo, setPatientNo] = useState("");
  const [form, setForm] = useState({
    firstName: patient?.firstName ?? "",
    lastName: patient?.lastName ?? "",
    gender: patient?.gender ?? "",
    dateOfBirth: patient?.dateOfBirth ?? "",
    nationalId: patient?.nationalId ?? "",
    phone: patient?.phone ?? "",
    nextOfKinName: patient?.nextOfKinName ?? "",
    nextOfKinPhone: patient?.nextOfKinPhone ?? "",
  });
  const text = (key: keyof typeof form, max: number, type = "text") => (
    <Input
      type={type}
      value={form[key]}
      maxLength={type === "date" ? undefined : max}
      max={type === "date" ? today() : undefined}
      onChange={(e) => setForm({ ...form, [key]: e.target.value })}
    />
  );
  const save = () => {
    const details = {
      firstName: form.firstName,
      lastName: form.lastName,
      gender: form.gender,
      dateOfBirth: orNull(form.dateOfBirth),
      nationalId: orNull(form.nationalId),
      phone: orNull(form.phone),
      nextOfKinName: orNull(form.nextOfKinName),
      nextOfKinPhone: orNull(form.nextOfKinPhone),
    };
    return patient
      ? hospitalApi.changePatient(patient.patientNo, details)
      : hospitalApi.register({ patientNo: orNull(patientNo), ...details });
  };
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={patient ? msg("party.edit", { name: patient.name }) : msg("hospital.register")}
      submitLabel={msg(patient ? "common.save" : "hospital.register")}
      action={save}
      refresh={refresh}
      onDone={onDone}
    >
      <div className="grid gap-4 sm:grid-cols-2">
        <Field label={msg("hospital.firstName")} required>
          {text("firstName", 100)}
        </Field>
        <Field label={msg("hospital.lastName")} required>
          {text("lastName", 100)}
        </Field>
      </div>
      <div className="grid grid-cols-2 gap-4">
        <Field label={msg("hospital.gender")} required>
          <Select value={form.gender} onChange={(e) => setForm({ ...form, gender: e.target.value })}>
            <option value="">{msg("hospital.gender.pick")}</option>
            <option value="F">{msg("hospital.gender.F")}</option>
            <option value="M">{msg("hospital.gender.M")}</option>
          </Select>
        </Field>
        <Field label={msg("hospital.birth")}>{text("dateOfBirth", 10, "date")}</Field>
        <Field label={msg("hospital.nationalId")}>{text("nationalId", 30)}</Field>
        <Field label={msg("hospital.phone")}>{text("phone", 30, "tel")}</Field>
      </div>
      <div className="grid gap-4 sm:grid-cols-2">
        <Field label={msg("hospital.kin")}>{text("nextOfKinName", 200)}</Field>
        <Field label={msg("hospital.kinPhone")}>{text("nextOfKinPhone", 30, "tel")}</Field>
      </div>
      {!patient && (
        <Field label={msg("hospital.patientNo")} hint={msg("hospital.patientNo.hint")}>
          <Input value={patientNo} maxLength={19} onChange={(e) => setPatientNo(e.target.value)} />
        </Field>
      )}
    </ActionDialog>
  );
}

/** A patient's membership of an insurer or scheme. The payer is what tells covers apart, so it stays. */
export function CoverDialog({
  patient,
  cover,
  onClose,
}: {
  patient: Patient;
  cover?: Cover;
  onClose: () => void;
}) {
  const { data: payers } = usePayers();
  const [form, setForm] = useState({
    payerCode: cover?.payerCode ?? "",
    memberNo: cover?.memberNo ?? "",
    validTo: cover?.validTo ?? "",
  });
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("hospital.cover.title", { name: patient.name })}
      submitLabel={msg("common.save")}
      action={() => hospitalApi.setCover(patient.patientNo, { ...form, validTo: orNull(form.validTo) })}
      refresh={refresh}
    >
      <Field label={msg("hospital.payer")} required>
        <Select
          value={form.payerCode}
          disabled={Boolean(cover)}
          onChange={(e) => setForm({ ...form, payerCode: e.target.value })}
        >
          <option value="">{msg("hospital.pickPayer")}</option>
          {payers
            ?.filter((p) => p.code === cover?.payerCode || (p.kind !== "Cash" && p.isActive))
            .map((p) => (
              <option key={p.code} value={p.code}>
                {p.name}
              </option>
            ))}
        </Select>
      </Field>
      <div className="grid grid-cols-2 gap-4">
        <Field label={msg("hospital.memberNo")} required>
          <Input
            value={form.memberNo}
            maxLength={50}
            onChange={(e) => setForm({ ...form, memberNo: e.target.value })}
          />
        </Field>
        <Field label={msg("hospital.validTo")} hint={msg("hospital.validTo.hint")}>
          <Input
            type="date"
            value={form.validTo}
            onChange={(e) => setForm({ ...form, validTo: e.target.value })}
          />
        </Field>
      </div>
    </ActionDialog>
  );
}

export function OpenVisitDialog({
  patient,
  onClose,
  onDone,
}: {
  patient: Patient;
  onClose: () => void;
  onDone: (visit: Visit) => void;
}) {
  const { data: payers } = usePayers();
  const paidBy = usePaidBy(patient);
  const [preAuthNo, setPreAuthNo] = useState("");
  const [branch, setBranch] = useState("");
  const asksFirst = payers?.find((p) => p.code === paidBy.payer)?.requiresPreAuth;
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("hospital.visit.openTitle", { name: patient.name })}
      description={msg("hospital.visit.openBody")}
      submitLabel={msg("hospital.visit.open")}
      action={() =>
        hospitalApi.openVisit({
          patientNo: patient.patientNo,
          payerCode: orNull(paidBy.payer),
          branch: orNull(branch),
          preAuthNo: asksFirst ? orNull(preAuthNo) : null,
        })
      }
      refresh={refresh}
      onDone={onDone}
    >
      <PaidByField {...paidBy} />
      {asksFirst && (
        <Field label={msg("hospital.preAuth")} hint={msg("hospital.preAuth.later")}>
          <Input value={preAuthNo} maxLength={50} onChange={(e) => setPreAuthNo(e.target.value)} />
        </Field>
      )}
      <BranchField value={branch} onChange={setBranch} />
    </ActionDialog>
  );
}

export function DeathDialog({ patient, onClose }: { patient: Patient; onClose: () => void }) {
  const [on, setOn] = useState(today());
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("hospital.death.title", { name: patient.name })}
      description={msg("hospital.death.body")}
      submitLabel={msg("hospital.death")}
      danger
      action={() => hospitalApi.recordDeath(patient.patientNo, on)}
      refresh={refresh}
    >
      <Field label={msg("hospital.death.on")} required>
        <Input type="date" max={today()} value={on} onChange={(e) => setOn(e.target.value)} />
      </Field>
    </ActionDialog>
  );
}
