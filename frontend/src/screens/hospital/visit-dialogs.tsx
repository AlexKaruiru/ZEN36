"use client";

import { useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { Alert, AmountInput, Checkbox, Combobox, Field, Input, Select, Textarea } from "@/components/ui";
import { hospitalApi, type Note, type Service, type Stage, type Visit } from "@/lib/api/hospital/hospital";
import { formatMoney, formatNumber, parseAmount } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { orNull } from "@/lib/text";
import { refresh, stages, useHospitalChoices, useInpatients, useServices, useWards } from "./shared";

/** What a dialog about a visit needs; every list of visits has these. */
export type VisitRef = Pick<Visit, "visitNo" | "patientName">;

export function MoveDialog({ visit, onClose }: { visit: VisitRef & { stage: Stage }; onClose: () => void }) {
  const [stage, setStage] = useState<Stage | "">("");
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("hospital.move.title", { name: visit.patientName })}
      submitLabel={msg("hospital.move")}
      action={() => hospitalApi.move(visit.visitNo, stage as Stage)}
      refresh={refresh}
    >
      <Field label={msg("hospital.move.to")} required>
        <Select value={stage} onChange={(e) => setStage(e.target.value as Stage)}>
          <option value="">{msg("hospital.move.pick")}</option>
          {stages
            .filter((s) => s !== "Ward" && s !== visit.stage)
            .map((s) => (
              <option key={s} value={s}>
                {msg(`hospital.stage.${s}`)}
              </option>
            ))}
        </Select>
      </Field>
    </ActionDialog>
  );
}

/** Within what a person can have: anything else is a typing mistake. The backend checks the same. */
const readings = [
  ["temperatureC", 25, 45, 0.1],
  ["pulse", 20, 250, 1],
  ["systolic", 40, 300, 1],
  ["diastolic", 20, 200, 1],
  ["respiratoryRate", 4, 80, 1],
  ["spO2", 40, 100, 1],
  ["weightKg", 0.1, 400, 0.1],
  ["heightCm", 20, 260, 0.1],
] as const;

export function VitalsDialog({ visit, onClose }: { visit: VisitRef; onClose: () => void }) {
  const [form, setForm] = useState<Partial<Record<(typeof readings)[number][0], string>>>({});
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("hospital.vitals.title", { name: visit.patientName })}
      description={msg("hospital.vitals.body")}
      submitLabel={msg("common.save")}
      disabled={!Object.values(form).some(Boolean)}
      action={() =>
        hospitalApi.takeVitals(
          visit.visitNo,
          Object.fromEntries(readings.map(([key]) => [key, form[key] ? Number(form[key]) : null])),
        )
      }
      refresh={refresh}
    >
      <div className="grid grid-cols-2 gap-4">
        {readings.map(([key, min, max, step]) => (
          <Field
            key={key}
            label={msg(`hospital.vitals.${key}`)}
            required={
              (key === "systolic" && Boolean(form.diastolic)) ||
              (key === "diastolic" && Boolean(form.systolic))
            }
          >
            <Input
              type="number"
              inputMode="decimal"
              min={min}
              max={max}
              step={step}
              value={form[key] ?? ""}
              onChange={(e) => setForm({ ...form, [key]: e.target.value })}
            />
          </Field>
        ))}
      </div>
    </ActionDialog>
  );
}

export const noteKinds: Note["kind"][] = [
  "Complaint",
  "History",
  "Examination",
  "Plan",
  "Progress",
  "Discharge",
];

export function NoteDialog({ visit, onClose }: { visit: Visit; onClose: () => void }) {
  // The first kind not written yet: complaint, history, examination, plan; after that, progress.
  const [kind, setKind] = useState<Note["kind"]>(
    noteKinds.slice(0, 4).find((k) => !visit.notes.some((n) => n.kind === k)) ?? "Progress",
  );
  const [text, setText] = useState("");
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("hospital.note.add")}
      description={msg("hospital.note.body")}
      submitLabel={msg("common.save")}
      action={() => hospitalApi.addNote(visit.visitNo, { kind, text })}
      refresh={refresh}
    >
      <Field label={msg("hospital.note.kind")}>
        <Select value={kind} onChange={(e) => setKind(e.target.value as typeof kind)}>
          {noteKinds.map((k) => (
            <option key={k} value={k}>
              {msg(`hospital.note.${k}`)}
            </option>
          ))}
        </Select>
      </Field>
      <Field label={msg("hospital.note")} required>
        <Textarea rows={7} maxLength={8000} value={text} onChange={(e) => setText(e.target.value)} />
      </Field>
    </ActionDialog>
  );
}

export function DiagnosisDialog({ visit, onClose }: { visit: Visit; onClose: () => void }) {
  const [form, setForm] = useState({ icd10Code: "", description: "" });
  const first = visit.diagnoses.length === 0;
  const [primary, setPrimary] = useState(first);
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("hospital.diagnosis.add")}
      submitLabel={msg("common.save")}
      action={() => hospitalApi.diagnose(visit.visitNo, { ...form, primary })}
      refresh={refresh}
    >
      <div className="grid gap-4 sm:grid-cols-[1fr_2fr]">
        <Field label={msg("hospital.icd")} required hint={msg("hospital.icd.hint")}>
          <Input
            value={form.icd10Code}
            maxLength={8}
            autoCapitalize="characters"
            onChange={(e) => setForm({ ...form, icd10Code: e.target.value.toUpperCase() })}
          />
        </Field>
        <Field label={msg("hospital.diagnosis")} required>
          <Input
            value={form.description}
            maxLength={300}
            onChange={(e) => setForm({ ...form, description: e.target.value })}
          />
        </Field>
      </div>
      <Checkbox
        label={msg("hospital.diagnosis.primary")}
        checked={primary}
        disabled={first}
        onCheckedChange={(on) => setPrimary(on === true)}
      />
    </ActionDialog>
  );
}

/** What the payer of this visit is charged for one. */
const priceFor = (service: Service, payerCode: string) =>
  service.payerPrices.find((p) => p.payerCode === payerCode)?.price ?? service.price;

export function OrderDialog({ visit, onClose }: { visit: Visit; onClose: () => void }) {
  const { data: services } = useServices();
  const { data: choices } = useHospitalChoices();
  const [code, setCode] = useState("");
  const [quantity, setQuantity] = useState("1");
  const [instructions, setInstructions] = useState("");
  const service = services?.find((s) => s.code === code);
  const inStore = choices?.items.find((i) => i.code === service?.itemCode);
  const drug = service?.department === "Pharmacy";
  const short = inStore !== undefined && inStore.quantity < parseAmount(quantity);
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("hospital.order.title", { name: visit.patientName })}
      submitLabel={msg("hospital.order")}
      action={() =>
        hospitalApi.order(visit.visitNo, {
          serviceCode: code,
          quantity: parseAmount(quantity),
          instructions: orNull(instructions),
        })
      }
      refresh={refresh}
    >
      <Field
        label={msg("hospital.service")}
        required
        hint={
          service &&
          msg("hospital.order.price", { price: formatMoney(priceFor(service, visit.payerCode)) }) +
            (inStore
              ? ` ${msg("hospital.order.inStore", { count: formatNumber(inStore.quantity), unit: inStore.unit })}`
              : "")
        }
      >
        <Combobox
          options={(services ?? [])
            .filter((s) => s.isActive && s.department !== "Ward")
            .map((s) => ({ value: s.code, label: s.name, hint: msg(`hospital.department.${s.department}`) }))}
          placeholder={msg(services ? "hospital.pickService" : "common.loading")}
          value={code}
          onChange={setCode}
        />
      </Field>
      <Field label={msg("doc.quantity")} required>
        <AmountInput value={quantity} onChange={(e) => setQuantity(e.target.value)} />
      </Field>
      {short && <Alert tone="warning">{msg("hospital.order.short")}</Alert>}
      <Field
        label={msg(drug ? "hospital.dose" : "hospital.instructions")}
        required={drug}
        hint={drug && msg("hospital.dose.hint")}
      >
        <Textarea
          rows={2}
          maxLength={1000}
          value={instructions}
          onChange={(e) => setInstructions(e.target.value)}
        />
      </Field>
    </ActionDialog>
  );
}

/** Gives a bed, or another one to somebody who already has one. */
export function BedDialog({
  visit,
  gender,
  inBed,
  onClose,
}: {
  visit: VisitRef;
  /** Where known, wards for the others are not offered. */
  gender?: string;
  inBed: boolean;
  onClose: () => void;
}) {
  const { data: wards } = useWards();
  const { data: inpatients } = useInpatients();
  const [wardCode, setWard] = useState("");
  const [bedNo, setBed] = useState("");
  const ward = wards?.find((w) => w.code === wardCode);
  const taken = new Set(inpatients?.filter((i) => i.wardCode === wardCode).map((i) => i.bedNo));
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg(inBed ? "hospital.bed.changeTitle" : "hospital.admit.title", { name: visit.patientName })}
      description={msg("hospital.admit.body")}
      submitLabel={msg(inBed ? "hospital.bed.change" : "hospital.admit")}
      action={() => hospitalApi.admit(visit.visitNo, { wardCode, bedNo: orNull(bedNo) })}
      refresh={refresh}
    >
      <div className="grid grid-cols-[2fr_1fr] gap-4">
        <Field label={msg("hospital.ward")} required>
          <Select
            value={wardCode}
            onChange={(e) => {
              setWard(e.target.value);
              setBed("");
            }}
          >
            <option value="">{msg("hospital.pickWard")}</option>
            {wards
              ?.filter((w) => !gender || !w.gender || w.gender === gender)
              .map((w) => (
                <option key={w.code} value={w.code} disabled={w.free <= 0}>
                  {msg("hospital.ward.free", { name: w.name, free: w.free })}
                </option>
              ))}
          </Select>
        </Field>
        <Field label={msg("hospital.bed")}>
          <Select value={bedNo} disabled={!ward} onChange={(e) => setBed(e.target.value)}>
            <option value="">{msg("hospital.bed.any")}</option>
            {Array.from({ length: ward?.bedCount ?? 0 }, (_, i) => String(i + 1))
              .filter((b) => !taken.has(b))
              .map((b) => (
                <option key={b}>{b}</option>
              ))}
          </Select>
        </Field>
      </div>
    </ActionDialog>
  );
}

export function DischargeDialog({
  visit,
  pendingOrders,
  onClose,
}: {
  visit: VisitRef;
  pendingOrders: number;
  onClose: () => void;
}) {
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("hospital.discharge.title", { name: visit.patientName })}
      description={msg("hospital.discharge.body")}
      submitLabel={msg("hospital.discharge")}
      action={() => hospitalApi.discharge(visit.visitNo)}
      refresh={refresh}
    >
      {pendingOrders > 0 && (
        <Alert tone="warning">{msg("hospital.pending.warn", { count: pendingOrders })}</Alert>
      )}
    </ActionDialog>
  );
}

export function PreAuthDialog({
  visit,
  onClose,
}: {
  visit: VisitRef & Pick<Visit, "preAuthNo">;
  onClose: () => void;
}) {
  const [number, setNumber] = useState(visit.preAuthNo ?? "");
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("hospital.preAuth")}
      description={msg("hospital.preAuth.body")}
      submitLabel={msg("common.save")}
      action={() => hospitalApi.setPreAuth(visit.visitNo, number.trim())}
      refresh={refresh}
    >
      <Field label={msg("ledger.col.number")}>
        <Input value={number} maxLength={50} onChange={(e) => setNumber(e.target.value)} />
      </Field>
    </ActionDialog>
  );
}
