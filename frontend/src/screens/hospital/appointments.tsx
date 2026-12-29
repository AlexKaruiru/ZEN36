"use client";

import { useQuery } from "@tanstack/react-query";
import { ChevronLeft, ChevronRight, Plus } from "lucide-react";
import { useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { PersonSelect } from "@/components/choice-select";
import { QueryState } from "@/components/query-state";
import {
  Badge,
  Button,
  Calendar,
  type Column,
  DataTable,
  EmptyState,
  Field,
  Input,
  type Layout,
  LayoutSwitch,
  PageHeader,
  Select,
  useCalendar,
} from "@/components/ui";
import { useCan, useWorkspace } from "@/components/workspace/workspace";
import { type Appointment, type HospitalChoices, hospitalApi } from "@/lib/api/hospital/hospital";
import { addDays, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { orNull } from "@/lib/text";
import {
  BranchField,
  PaidByField,
  PatientSelect,
  refresh,
  useHospitalChoices,
  usePaidBy,
  usePatient,
  visitPath,
} from "./shared";

const clock = new Intl.DateTimeFormat("en-GB", { hour: "2-digit", minute: "2-digit" });
const timeOf = (a: Appointment) => clock.format(new Date(a.startsAt));
const tones = { Booked: "primary", Arrived: "success", Cancelled: "neutral", NoShow: "danger" } as const;

const personName = (choices: HospitalChoices | undefined, userName: string) =>
  choices?.users.find((u) => u.code === userName)?.name ?? userName;

export default function AppointmentsScreen() {
  const { open } = useWorkspace();
  const canBook = useCan("hms.appointments");
  const canReceive = useCan("hms.patients.manage");
  const { data: choices } = useHospitalChoices();
  const [layout, setLayout] = useState<Layout>("list");
  const { range, props: calendar } = useCalendar("week");
  const { day, onDay: setDay } = calendar;
  const asCalendar = layout === "calendar";
  const [clinician, setClinician] = useState("");
  const [booking, setBooking] = useState(false);
  const [dialog, setDialog] = useState<{ appointment: Appointment; what: "arrive" | "cancel" } | null>(null);
  const appointments = useQuery({
    queryKey: ["hospital", "appointments", ...(asCalendar ? [range.from, range.to] : [day])],
    queryFn: () =>
      asCalendar ? hospitalApi.appointments(range.from, range.to) : hospitalApi.appointments(day),
    placeholderData: asCalendar ? (before) => before : undefined,
  });
  const button = (appointment: Appointment, what: "arrive" | "cancel") => (
    <Button
      variant="ghost"
      size="sm"
      aria-label={msg(`hospital.${what}.title`, { name: appointment.patientName })}
      onClick={() => setDialog({ appointment, what })}
    >
      {msg(what === "arrive" ? "hospital.arrive" : "common.cancel")}
    </Button>
  );
  const columns: Column<Appointment>[] = [
    { id: "time", accessorFn: timeOf, header: msg("hospital.time") },
    { accessorKey: "patientName", header: msg("hospital.patient"), meta: { primary: true } },
    {
      id: "clinician",
      accessorFn: (a) => personName(choices, a.clinician),
      header: msg("hospital.clinician"),
    },
    {
      id: "minutes",
      accessorFn: (a) => msg("hospital.minutes", { count: a.minutes }),
      header: msg("hospital.howLong"),
    },
    { accessorKey: "reason", header: msg("hospital.reason") },
    {
      id: "status",
      accessorFn: (a) => msg(`hospital.appointment.${a.status}`),
      header: msg("ledger.col.status"),
      cell: ({ row: { original: a } }) => (
        <Badge tone={tones[a.status]}>{msg(`hospital.appointment.${a.status}`)}</Badge>
      ),
    },
    {
      id: "actions",
      header: msg("common.action"),
      enableSorting: false,
      cell: ({ row: { original: a } }) => (
        <span className="flex gap-1">
          {a.status === "Booked" && canReceive && button(a, "arrive")}
          {a.status === "Booked" && canBook && button(a, "cancel")}
          {a.visitNo && (
            <Button variant="ghost" size="sm" onClick={() => open(visitPath(a.visitNo ?? ""))}>
              {msg("hospital.visit.see")}
            </Button>
          )}
        </span>
      ),
    },
  ];
  const step = (days: number, label: string) => (
    <Button variant="secondary" aria-label={label} onClick={() => setDay(addDays(day, days))}>
      {days < 0 ? <ChevronLeft aria-hidden /> : <ChevronRight aria-hidden />}
    </Button>
  );
  return (
    <>
      <PageHeader
        title={msg("menu.hms.appointments")}
        description={msg("hospital.appointments.intro")}
        actions={
          canBook && (
            <Button onClick={() => setBooking(true)}>
              <Plus aria-hidden />
              {msg("hospital.book")}
            </Button>
          )
        }
      />
      <QueryState query={appointments}>
        {(all) => {
          const clinicians = [...new Set(all.map((a) => a.clinician))];
          const only = clinicians.includes(clinician) ? clinician : "";
          const rows = only ? all.filter((a) => a.clinician === only) : all;
          const filter = clinicians.length > 1 && (
            <Select
              aria-label={msg("hospital.clinician")}
              value={only}
              onChange={(e) => setClinician(e.target.value)}
            >
              <option value="">{msg("hospital.allClinicians")}</option>
              {clinicians.map((c) => (
                <option key={c} value={c}>
                  {personName(choices, c)}
                </option>
              ))}
            </Select>
          );
          const layouts = <LayoutSwitch value={layout} onChange={setLayout} />;
          if (asCalendar) {
            return (
              <Calendar
                label={msg("menu.hms.appointments")}
                items={rows
                  .filter((a) => a.status !== "Cancelled")
                  .map((a) => ({
                    id: a.id,
                    title: a.patientName,
                    detail: [
                      personName(choices, a.clinician),
                      msg("hospital.minutes", { count: a.minutes }),
                      a.reason,
                    ]
                      .filter(Boolean)
                      .join(" · "),
                    from: today(new Date(a.startsAt)),
                    time: timeOf(a),
                    tone: tones[a.status],
                    onOpen: a.visitNo
                      ? () => open(visitPath(a.visitNo ?? ""))
                      : a.status === "Booked" && canReceive
                        ? () => setDialog({ appointment: a, what: "arrive" })
                        : undefined,
                  }))}
                toolbar={
                  <>
                    {filter}
                    {layouts}
                  </>
                }
                {...calendar}
              />
            );
          }
          return (
            <DataTable
              label={msg("menu.hms.appointments")}
              columns={columns}
              rows={rows}
              rowId={(a) => a.id}
              toolbar={
                <>
                  <span className="flex gap-1">
                    {step(-1, msg("hospital.dayBefore"))}
                    <Input
                      type="date"
                      aria-label={msg("hospital.day")}
                      value={day}
                      onChange={(e) => e.target.value && setDay(e.target.value)}
                    />
                    {step(1, msg("hospital.dayAfter"))}
                  </span>
                  {filter}
                  {layouts}
                </>
              }
              empty={<EmptyState title={msg("hospital.appointments.empty")} />}
            />
          );
        }}
      </QueryState>
      {booking && (
        <BookDialog
          day={[day, today()].sort()[1] ?? day}
          onClose={() => setBooking(false)}
          onBooked={setDay}
        />
      )}
      {dialog?.what === "arrive" && (
        <ArriveDialog
          appointment={dialog.appointment}
          onClose={() => setDialog(null)}
          onDone={(a) => a.visitNo && open(visitPath(a.visitNo))}
        />
      )}
      {dialog?.what === "cancel" && (
        <CancelDialog appointment={dialog.appointment} onClose={() => setDialog(null)} />
      )}
    </>
  );
}

function BookDialog({
  day,
  onClose,
  onBooked,
}: {
  day: string;
  onClose: () => void;
  /** The day it was booked for, to show it. */
  onBooked: (day: string) => void;
}) {
  const { data: choices } = useHospitalChoices();
  const [form, setForm] = useState({
    patientNo: "",
    clinician: "",
    day,
    time: "",
    minutes: "20",
    reason: "",
    branch: "",
  });
  const set = (part: Partial<typeof form>) => setForm({ ...form, ...part });
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("hospital.book")}
      submitLabel={msg("hospital.book.do")}
      action={() =>
        hospitalApi.book({
          patientNo: form.patientNo,
          clinician: form.clinician,
          startsAt: new Date(`${form.day}T${form.time}`).toISOString(),
          minutes: Number(form.minutes),
          reason: orNull(form.reason),
          branch: orNull(form.branch),
        })
      }
      refresh={refresh}
      onDone={() => onBooked(form.day)}
    >
      <Field label={msg("hospital.patient")} required>
        <PatientSelect value={form.patientNo} onChange={(patientNo) => set({ patientNo })} />
      </Field>
      <Field label={msg("hospital.clinician")} required>
        <PersonSelect
          people={choices?.users}
          value={form.clinician}
          onChange={(clinician) => set({ clinician })}
        />
      </Field>
      <div className="grid gap-4 sm:grid-cols-3">
        <Field label={msg("hospital.day")} required>
          <Input type="date" min={today()} value={form.day} onChange={(e) => set({ day: e.target.value })} />
        </Field>
        <Field label={msg("hospital.time")} required>
          <Input type="time" value={form.time} onChange={(e) => set({ time: e.target.value })} />
        </Field>
        <Field label={msg("hospital.howLong")}>
          <Select value={form.minutes} onChange={(e) => set({ minutes: e.target.value })}>
            {[10, 15, 20, 30, 45, 60, 90, 120].map((m) => (
              <option key={m} value={m}>
                {msg("hospital.minutes", { count: m })}
              </option>
            ))}
          </Select>
        </Field>
      </div>
      <Field label={msg("hospital.reason")}>
        <Input value={form.reason} maxLength={500} onChange={(e) => set({ reason: e.target.value })} />
      </Field>
      <BranchField value={form.branch} onChange={(branch) => set({ branch })} />
    </ActionDialog>
  );
}

function ArriveDialog({
  appointment,
  onClose,
  onDone,
}: {
  appointment: Appointment;
  onClose: () => void;
  onDone: (appointment: Appointment) => void;
}) {
  const { data: patient } = usePatient(appointment.patientNo);
  const paidBy = usePaidBy(patient);
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("hospital.arrive.title", { name: appointment.patientName })}
      description={msg(patient?.openVisitNo ? "hospital.arrive.joins" : "hospital.arrive.body")}
      submitLabel={msg("hospital.arrive")}
      disabled={!patient}
      action={() => hospitalApi.arrive(appointment.id, paidBy.payer)}
      refresh={refresh}
      onDone={onDone}
    >
      {patient && !patient.openVisitNo && <PaidByField {...paidBy} />}
    </ActionDialog>
  );
}

function CancelDialog({ appointment, onClose }: { appointment: Appointment; onClose: () => void }) {
  const [why, setWhy] = useState<"cancelled" | "noShow">("cancelled");
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("hospital.cancel.title", { name: appointment.patientName })}
      submitLabel={msg("hospital.cancel.do")}
      danger
      action={() => hospitalApi.cancelAppointment(appointment.id, why === "noShow")}
      refresh={refresh}
    >
      <Field label={msg("hospital.cancel.why")}>
        <Select value={why} onChange={(e) => setWhy(e.target.value as typeof why)}>
          <option value="cancelled">{msg("hospital.cancel.cancelled")}</option>
          <option value="noShow">{msg("hospital.appointment.NoShow")}</option>
        </Select>
      </Field>
    </ActionDialog>
  );
}
