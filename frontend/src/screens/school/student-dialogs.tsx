"use client";

import { useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { Field, Input, Select, YearSelect } from "@/components/ui";
import { type Student, schoolApi } from "@/lib/api/school/school";
import { today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { orNull } from "@/lib/text";
import { refresh, StreamSelect, thisYear, useGrades } from "./shared";

/** Admits a student, or changes one's details. */
export function StudentDialog({
  student,
  onClose,
  onDone,
}: {
  student?: Student;
  onClose: () => void;
  onDone?: (student: Student) => void;
}) {
  const { data: grades } = useGrades();
  const [place, setPlace] = useState({ admissionNo: "", streamCode: "", admittedOn: today() });
  const [year, setYear] = useState(thisYear());
  const [form, setForm] = useState({
    firstName: student?.firstName ?? "",
    otherNames: student?.otherNames ?? "",
    lastName: student?.lastName ?? "",
    gender: student?.gender ?? "",
    dateOfBirth: student?.dateOfBirth ?? "",
    guardianName: student?.guardianName ?? "",
    guardianPhone: student?.guardianPhone ?? "",
    guardianEmail: student?.guardianEmail ?? "",
  });
  const text = (key: keyof typeof form, max: number, type = "text") => (
    <Input
      type={type}
      value={form[key]}
      maxLength={max}
      onChange={(e) => setForm({ ...form, [key]: e.target.value })}
    />
  );
  const save = () => {
    const details = {
      firstName: form.firstName,
      lastName: form.lastName,
      otherNames: orNull(form.otherNames),
      gender: orNull(form.gender),
      dateOfBirth: orNull(form.dateOfBirth),
      guardianName: orNull(form.guardianName),
      guardianPhone: orNull(form.guardianPhone),
      guardianEmail: orNull(form.guardianEmail),
    };
    return student
      ? schoolApi.changeStudent(student.admissionNo, details)
      : schoolApi.admit({ ...place, year, ...details });
  };
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={student ? msg("party.edit", { name: student.fullName }) : msg("school.admit")}
      submitLabel={msg(student ? "common.save" : "school.admit")}
      action={save}
      refresh={refresh}
      onDone={onDone}
    >
      {!student && (
        <div className="grid grid-cols-2 gap-4">
          <Field label={msg("school.admissionNo")} required>
            <Input
              value={place.admissionNo}
              maxLength={12}
              onChange={(e) => setPlace({ ...place, admissionNo: e.target.value })}
            />
          </Field>
          <Field label={msg("school.admittedOn")} required>
            <Input
              type="date"
              value={place.admittedOn}
              onChange={(e) => setPlace({ ...place, admittedOn: e.target.value })}
            />
          </Field>
          <Field label={msg("school.stream")} required>
            <StreamSelect
              grades={grades}
              value={place.streamCode}
              onChange={(streamCode) => setPlace({ ...place, streamCode })}
              none={msg("school.pickStream")}
            />
          </Field>
          <Field label={msg("month.year")}>
            <YearSelect ahead value={year} onChange={setYear} />
          </Field>
        </div>
      )}
      <div className="grid gap-4 sm:grid-cols-3">
        <Field label={msg("school.firstName")} required>
          {text("firstName", 60)}
        </Field>
        <Field label={msg("school.otherNames")}>{text("otherNames", 100)}</Field>
        <Field label={msg("school.lastName")} required>
          {text("lastName", 60)}
        </Field>
      </div>
      <div className="grid grid-cols-2 gap-4">
        <Field label={msg("school.gender")}>
          <Select value={form.gender} onChange={(e) => setForm({ ...form, gender: e.target.value })}>
            <option value="">{msg("school.gender.none")}</option>
            <option value="F">{msg("school.gender.one.F")}</option>
            <option value="M">{msg("school.gender.one.M")}</option>
          </Select>
        </Field>
        <Field label={msg("school.birth")}>{text("dateOfBirth", 10, "date")}</Field>
      </div>
      <Field label={msg("school.guardian")}>{text("guardianName", 150)}</Field>
      <div className="grid gap-4 sm:grid-cols-2">
        <Field label={msg("school.phone")}>{text("guardianPhone", 30, "tel")}</Field>
        <Field label={msg("school.email")}>{text("guardianEmail", 200, "email")}</Field>
      </div>
    </ActionDialog>
  );
}

export function MoveDialog({ student, onClose }: { student: Student; onClose: () => void }) {
  const { data: grades } = useGrades();
  const [stream, setStream] = useState("");
  const [year, setYear] = useState(student.year ?? thisYear());
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("school.move.title", { name: student.fullName })}
      description={msg("school.move.body")}
      submitLabel={msg("school.move")}
      action={() => schoolApi.move(student.admissionNo, { year, streamCode: stream })}
      refresh={refresh}
    >
      <div className="grid grid-cols-2 gap-4">
        <Field label={msg("school.stream")} required>
          <StreamSelect grades={grades} value={stream} onChange={setStream} none={msg("school.pickStream")} />
        </Field>
        <Field label={msg("month.year")}>
          <YearSelect ahead value={year} onChange={setYear} />
        </Field>
      </div>
    </ActionDialog>
  );
}

export function LeaveDialog({ student, onClose }: { student: Student; onClose: () => void }) {
  const [status, setStatus] = useState<"Left" | "Graduated">("Left");
  const [on, setOn] = useState(today());
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("school.leave.title", { name: student.fullName })}
      description={msg("school.leave.body")}
      submitLabel={msg("common.save")}
      danger
      action={() => schoolApi.leave(student.admissionNo, { status, on })}
      refresh={refresh}
    >
      <div className="grid grid-cols-2 gap-4">
        <Field label={msg("school.leave.why")}>
          <Select value={status} onChange={(e) => setStatus(e.target.value as typeof status)}>
            <option value="Left">{msg("school.student.Left")}</option>
            <option value="Graduated">{msg("school.student.Graduated")}</option>
          </Select>
        </Field>
        <Field label={msg("school.lastDay")} required>
          <Input type="date" min={student.admittedOn} value={on} onChange={(e) => setOn(e.target.value)} />
        </Field>
      </div>
    </ActionDialog>
  );
}
