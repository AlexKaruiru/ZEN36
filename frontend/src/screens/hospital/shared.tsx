"use client";

import { keepPreviousData, type QueryKey, useQuery } from "@tanstack/react-query";
import { useDeferredValue, useState } from "react";
import { ChoiceSelect } from "@/components/choice-select";
import { Badge, Combobox, Field, Select, TextLink } from "@/components/ui";
import { ScreenLink } from "@/components/workspace/workspace";
import { hospitalApi, type Patient, type Payer, type Stage } from "@/lib/api/hospital/hospital";
import { today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";

export const paths = {
  patients: "/hospital/patients",
  visits: "/hospital/visits",
  billing: "/hospital/billing",
};
/** What is out of date after any change here. */
export const refresh: QueryKey[] = [["hospital"]];
/** Lists others add to all day (the queue, the laboratory's work) look again by themselves. */
export const live = { refetchInterval: 30_000 };

export const useHospitalChoices = () =>
  useQuery({ queryKey: ["hospital", "choices"], queryFn: hospitalApi.choices });
export const usePayers = () => useQuery({ queryKey: ["hospital", "payers"], queryFn: hospitalApi.payers });
export const useServices = () =>
  useQuery({ queryKey: ["hospital", "services"], queryFn: hospitalApi.services });
export const useWards = () => useQuery({ queryKey: ["hospital", "wards"], queryFn: hospitalApi.wards });
export const useInpatients = () =>
  useQuery({ queryKey: ["hospital", "inpatients"], queryFn: hospitalApi.inpatients, ...live });
export const useQueue = () =>
  useQuery({ queryKey: ["hospital", "queue"], queryFn: hospitalApi.queue, ...live });
export const usePatient = (no: string) =>
  useQuery({
    queryKey: ["hospital", "patient", no],
    queryFn: () => hospitalApi.patient(no),
    enabled: no !== "",
  });

/** The latest registered, or what the server finds. */
export function usePatients(typed: string) {
  const q = useDeferredValue(typed.trim());
  return useQuery({
    queryKey: ["hospital", "patients", q],
    queryFn: () => hospitalApi.patients(q),
    placeholderData: keepPreviousData,
  });
}

export const visitPath = (no: string) => `${paths.visits}/${encodeURIComponent(no)}`;
export const patientPath = (no: string) => `${paths.patients}/${encodeURIComponent(no)}`;
export const billPath = (no: string) => `${paths.billing}/${encodeURIComponent(no)}`;

export const payerName = (payers: Payer[] | undefined, code: string) =>
  payers?.find((p) => p.code === code)?.name ?? code;
export const genderText = (gender: string) => msg(gender === "F" ? "hospital.gender.F" : "hospital.gender.M");

/** "36 years"; months for a small child. */
export function ageText(born: string, on = today()): string {
  const [y = 0, m = 0, d = 0] = born.split("-").map(Number);
  const [ty = 0, tm = 0, td = 0] = on.split("-").map(Number);
  const months = Math.max(0, (ty - y) * 12 + tm - m - (td < d ? 1 : 0));
  return months < 24
    ? msg("hospital.age.months", { count: months })
    : msg("hospital.age.years", { count: Math.floor(months / 12) });
}

/** In the order a visit goes. "Ward" goes with having a bed, nobody chooses it. */
export const stages: Stage[] = [
  "Triage",
  "Consultation",
  "Laboratory",
  "Imaging",
  "Pharmacy",
  "Ward",
  "Billing",
];

export function StageBadge({ stage, closed }: { stage: Stage; closed?: boolean }) {
  if (closed) return <Badge>{msg("hospital.closed")}</Badge>;
  return (
    <Badge tone={stage === "Billing" ? "success" : stage === "Triage" ? "warning" : "primary"}>
      {msg(`hospital.stage.${stage}`)}
    </Badge>
  );
}

/** Somebody registered, found by name, number, phone or ID. */
export function PatientSelect({ value, onChange }: { value: string; onChange: (patientNo: string) => void }) {
  const [typed, setTyped] = useState("");
  const { data } = usePatients(typed);
  return (
    <Combobox
      options={(data ?? [])
        .filter((p) => p.status === "Active")
        .map((p) => ({
          value: p.patientNo,
          label: p.name,
          hint: [p.patientNo, p.dateOfBirth && ageText(p.dateOfBirth)].filter(Boolean).join(", "),
        }))}
      onSearch={setTyped}
      placeholder={msg(data ? "hospital.pickPatient" : "common.loading")}
      value={value}
      onChange={onChange}
    />
  );
}

export function PatientLink({ no, name }: { no: string; name: string }) {
  return (
    <TextLink asChild>
      <ScreenLink href={patientPath(no)}>{name}</ScreenLink>
    </TextLink>
  );
}

const validCovers = (patient: Patient, on: string) =>
  patient.covers.filter((c) => !c.validTo || c.validTo >= on);

/** Who pays a new visit: the first cover that is still valid, until something else is chosen. "" = cash. */
export function usePaidBy(patient: Patient | undefined) {
  const [chosen, setChosen] = useState<string | null>(null);
  const covers = patient ? validCovers(patient, today()) : [];
  return { covers, payer: chosen ?? covers[0]?.payerCode ?? "", setPayer: setChosen };
}

export function PaidByField({ covers, payer, setPayer }: ReturnType<typeof usePaidBy>) {
  const { data: payers } = usePayers();
  return (
    <Field label={msg("hospital.paidBy")} hint={covers.length === 0 && msg("hospital.paidBy.noCover")}>
      <Select value={payer} onChange={(e) => setPayer(e.target.value)}>
        <option value="">{msg("hospital.cash")}</option>
        {covers.map((c) => (
          <option key={c.payerCode} value={c.payerCode}>
            {`${payerName(payers, c.payerCode)}, ${c.memberNo}`}
          </option>
        ))}
      </Select>
    </Field>
  );
}

/** Only where there is more than one place to be. */
export function BranchField({ value, onChange }: { value: string; onChange: (code: string) => void }) {
  const { data: choices } = useHospitalChoices();
  if (!choices || choices.branches.length < 2) return null;
  return (
    <Field label={msg("hospital.branch")}>
      <ChoiceSelect
        options={choices.branches}
        placeholder={msg("hospital.pickBranch")}
        value={value}
        onChange={onChange}
      />
    </Field>
  );
}
