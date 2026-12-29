import { get, query, send } from "../client";
import type { components } from "../schema";

type Schemas = components["schemas"];

export type HospitalChoices = Schemas["HospitalChoicesDto"];
export type Payer = Schemas["PayerDto"];
export type Service = Schemas["ServiceDto"];
export type Department = Service["department"];
export type Ward = Schemas["WardDto"];
export type Patient = Schemas["PatientDto"];
export type PatientDetails = Schemas["UpdatePatientRequest"];
export type Cover = Schemas["PatientCoverDto"];
export type PatientVisit = Schemas["PatientVisitDto"];
export type Appointment = Schemas["AppointmentDto"];
export type Visit = Schemas["VisitDto"];
export type Stage = Visit["stage"];
export type Vitals = Schemas["VitalsDto"];
export type Note = Schemas["NoteDto"];
export type Order = Schemas["OrderDto"];
export type Charge = Schemas["ChargeDto"];
export type QueueEntry = Schemas["QueueEntryDto"];
export type Work = Schemas["WorklistEntryDto"];
export type Inpatient = Schemas["InpatientDto"];
export type BilledVisit = Schemas["BilledVisitDto"];
export type Bill = Schemas["VisitBillDto"];
export type VisitInvoice = Schemas["VisitInvoiceDto"];
export type Claim = Schemas["ClaimDto"];

const root = "/v1/hms";
const at = (list: string, code: string) => `${root}/${list}/${encodeURIComponent(code)}`;

export const hospitalApi = {
  choices: () => get<HospitalChoices>(`${root}/choices`),
  payers: () => get<Payer[]>(`${root}/payers`),
  addPayer: (body: Schemas["CreatePayerRequest"]) => send<Payer>("POST", `${root}/payers`, body),
  changePayer: (code: string, body: Schemas["UpdatePayerRequest"]) =>
    send<Payer>("PUT", at("payers", code), body),
  services: () => get<Service[]>(`${root}/services`),
  addService: (body: Schemas["CreateServiceRequest"]) => send<Service>("POST", `${root}/services`, body),
  changeService: (code: string, body: Schemas["UpdateServiceRequest"]) =>
    send<Service>("PUT", at("services", code), body),
  /** No price and not excluded: back to the normal price. */
  setRate: (code: string, body: Schemas["SetPayerPriceRequest"]) =>
    send<Service>("PUT", `${at("services", code)}/payer-price`, body),
  wards: () => get<Ward[]>(`${root}/wards`),
  addWard: (body: Schemas["CreateWardRequest"]) => send<Ward>("POST", `${root}/wards`, body),
  changeWard: (code: string, body: Schemas["UpdateWardRequest"]) =>
    send<Ward>("PUT", at("wards", code), body),
  inpatients: () => get<Inpatient[]>(`${root}/wards/patients`),

  /** The latest registered when nothing is searched. At most 50. */
  patients: (q: string) => get<Patient[]>(`${root}/patients${query({ q })}`),
  patient: (no: string) => get<Patient>(at("patients", no)),
  register: (body: Schemas["RegisterPatientRequest"]) => send<Patient>("POST", `${root}/patients`, body),
  changePatient: (no: string, body: PatientDetails) => send<Patient>("PUT", at("patients", no), body),
  setCover: (no: string, body: Schemas["SetCoverRequest"]) =>
    send<Patient>("PUT", `${at("patients", no)}/cover`, body),
  recordDeath: (no: string, on: string) =>
    send<Patient>("POST", `${at("patients", no)}/death${query({ on })}`, undefined),
  visitsOf: (no: string) => get<PatientVisit[]>(`${at("patients", no)}/visits`),

  /** One day, or up to and with the day `to`. */
  appointments: (date: string, to?: string) =>
    get<Appointment[]>(`${root}/appointments${query({ date, to })}`),
  book: (body: Schemas["BookAppointmentRequest"]) => send<Appointment>("POST", `${root}/appointments`, body),
  arrive: (id: string, payer: string) =>
    send<Appointment>("POST", `${root}/appointments/${id}/arrive${query({ payer })}`, undefined),
  cancelAppointment: (id: string, noShow: boolean) =>
    send<Appointment>("POST", `${root}/appointments/${id}/cancel${query({ noShow })}`, undefined),

  queue: () => get<QueueEntry[]>(`${root}/visits/queue`),
  visit: (no: string) => get<Visit>(at("visits", no)),
  openVisit: (body: Schemas["OpenVisitRequest"]) => send<Visit>("POST", `${root}/visits`, body),
  move: (no: string, stage: Stage) =>
    send<Visit>("POST", `${at("visits", no)}/stage${query({ stage })}`, undefined),
  setPreAuth: (no: string, number: string) =>
    send<Visit>("PUT", `${at("visits", no)}/pre-auth${query({ number })}`, undefined),
  takeVitals: (no: string, body: Schemas["VitalsRequest"]) =>
    send<Visit>("POST", `${at("visits", no)}/vitals`, body),
  addNote: (no: string, body: Schemas["NoteRequest"]) =>
    send<Visit>("POST", `${at("visits", no)}/notes`, body),
  diagnose: (no: string, body: Schemas["DiagnosisRequest"]) =>
    send<Visit>("POST", `${at("visits", no)}/diagnoses`, body),
  order: (no: string, body: Schemas["OrderRequest"]) =>
    send<Order>("POST", `${at("visits", no)}/orders`, body),
  /** Also moves someone already in a bed. */
  admit: (no: string, body: Schemas["AdmitRequest"]) =>
    send<Visit>("POST", `${at("visits", no)}/admit`, body),
  discharge: (no: string) => send<Visit>("POST", `${at("visits", no)}/discharge`, undefined),

  worklist: (department: Department) => get<Work[]>(`${root}/orders/worklist${query({ department })}`),
  enterResult: (id: string, body: Schemas["ResultRequest"]) =>
    send<Order>("POST", `${root}/orders/${id}/result`, body),
  verify: (id: string) => send<Order>("POST", `${root}/orders/${id}/verify`, undefined),
  dispense: (id: string) => send<Order>("POST", `${root}/orders/${id}/dispense`, undefined),
  done: (id: string) => send<Order>("POST", `${root}/orders/${id}/done`, undefined),
  cancelOrder: (id: string) => send<Order>("POST", `${root}/orders/${id}/cancel`, undefined),

  bill: (no: string) => get<Bill>(`${at("visits", no)}/bill`),
  billNow: (no: string) => send<Bill>("POST", `${at("visits", no)}/bill`, undefined),
  reopen: (no: string) => send<Bill>("POST", `${at("visits", no)}/reopen`, undefined),
  billed: (range: { from: string; to: string }) =>
    get<BilledVisit[]>(`${root}/visits/billed${query({ ...range })}`),
  claims: (range: { from: string; to: string }) => get<Claim[]>(`${root}/claims${query({ ...range })}`),
  submitClaims: (body: Schemas["SubmitClaimsRequest"]) =>
    send<Schemas["ClaimSubmissionDto"]>("POST", `${root}/claims/submit`, body),
};
