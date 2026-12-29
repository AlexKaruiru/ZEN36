import { get, query, send } from "../client";
import { ApiProblem } from "../problem";
import type { components } from "../schema";

type Schemas = components["schemas"];

export type Obligation = Schemas["TaxObligationDto"];
export type ObligationKind = Obligation["kind"];
export type CalendarEntry = Schemas["CalendarEntryDto"];
export type TaxReturn = Schemas["TaxReturnDto"];
export type ReturnDocument = Schemas["ReturnDocumentDto"];
export type Certificate = Schemas["CertificateDto"];
export type EtimsDocument = Schemas["EtimsDocumentDto"];

const root = "/v1/tax";
/** A month of one tax: "VAT", 2026, 11. */
export interface ReturnKey {
  code: string;
  year: number;
  month: number;
}
const one = ({ code, year, month }: ReturnKey) =>
  `${root}/returns/${encodeURIComponent(code)}/${year}/${month}`;

export const taxApi = {
  obligations: () => get<Obligation[]>(`${root}/obligations`),
  addObligation: (request: Schemas["CreateTaxObligationRequest"]) =>
    send<Obligation>("POST", `${root}/obligations`, request),
  updateObligation: (code: string, request: Schemas["UpdateTaxObligationRequest"]) =>
    send<Obligation>("PUT", `${root}/obligations/${encodeURIComponent(code)}`, request),
  /** The usual Kenyan ones that are missing. */
  addKenyan: (startsOn: string) =>
    send<Obligation[]>("POST", `${root}/obligations/kenya-defaults${query({ startsOn })}`, {}),

  calendar: (year: number) => get<CalendarEntry[]>(`${root}/calendar${query({ year })}`),
  returns: (year: number) => get<TaxReturn[]>(`${root}/returns${query({ year })}`),
  /** Null while nobody has prepared it. */
  return: (key: ReturnKey) =>
    get<TaxReturn>(one(key)).catch((error: unknown) => {
      if (error instanceof ApiProblem && error.status === 404) return null;
      throw error;
    }),
  documents: (key: ReturnKey) => get<ReturnDocument[]>(`${one(key)}/documents`),
  /** What payroll owes for a tax that is entered by hand; null when it has nothing. */
  payrollAmount: (key: ReturnKey) => get<Schemas["PayrollAmountDto"]>(`${one(key)}/payroll-amount`),
  /** Works it out, or again while it is a draft; the amount only for a tax that is entered by hand. */
  prepare: ({ code, ...period }: ReturnKey, amount: number | null) =>
    send<TaxReturn>("POST", `${root}/returns`, { obligationCode: code, ...period, amount }),
  file: (key: ReturnKey, acknowledgementNo: string) =>
    send<TaxReturn>("POST", `${one(key)}/file`, { acknowledgementNo }),
  pay: (key: ReturnKey, request: Schemas["PayReturnRequest"]) =>
    send<TaxReturn>("POST", `${one(key)}/pay`, request),

  /** Of a whole year, voided ones too. */
  certificates: (year: number) => get<Certificate[]>(`${root}/certificates${query({ year })}`),
  addCertificate: (request: Schemas["CreateCertificateRequest"]) =>
    send<Certificate>("POST", `${root}/certificates`, request),
  voidCertificate: (id: string, reason: string) =>
    send<Certificate>("POST", `${root}/certificates/${id}/void`, { reason }),

  etimsSetup: () => get<Schemas["EtimsSetupDto"]>(`${root}/etims/setup`),
  etims: (range: { from: string; to: string }) => get<EtimsDocument[]>(`${root}/etims${query(range)}`),
  queueEtims: (range: { from: string; to: string }) =>
    send<Schemas["EtimsQueueResultDto"]>("POST", `${root}/etims/queue`, range),
  sendEtims: () => send<Schemas["EtimsSendResultDto"]>("POST", `${root}/etims/send`, {}),
  retryEtims: () => send<Schemas["EtimsRetryResultDto"]>("POST", `${root}/etims/retry`, {}),
};
