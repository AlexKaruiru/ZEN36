import { get, query, send } from "../client";
import type { components } from "../schema";

type Schemas = components["schemas"];

export type Contract = Schemas["ContractDto"];
export type LegalCase = Schemas["CaseDto"];
export type Obligation = Schemas["ObligationDto"];
export type LegalFee = Schemas["LegalFeeDto"];
export type Reminder = Schemas["ReminderDto"];

/** One of them: what a lawyer's invoice is for. */
export type FeeTarget = { caseId: string } | { contractId: string };

const root = "/v1/legal";
const contracts = `${root}/contracts`;
const cases = `${root}/cases`;
const obligations = `${root}/obligations`;
const fees = `${root}/fees`;

/** Changes an existing record, or adds one. */
const save = <T>(path: string, id: string | undefined, request: unknown) =>
  id ? send<T>("PUT", `${path}/${id}`, request) : send<T>("POST", path, request);

export const legalApi = {
  choices: () => get<Schemas["LegalChoicesDto"]>(`${root}/choices`),

  contracts: () => get<Contract[]>(contracts),
  contract: (id: string) => get<Contract>(`${contracts}/${id}`),
  saveContract: (id: string | undefined, request: Schemas["CreateContractRequest"]) =>
    save<Contract>(contracts, id, request),
  decide: (id: string, decision: "approve" | "reject", remarks: string | null) =>
    send<Contract>("POST", `${contracts}/${id}/${decision}`, { remarks }),
  renew: (id: string, request: Schemas["RenewContractRequest"]) =>
    send<Contract>("POST", `${contracts}/${id}/renew`, request),
  terminate: (id: string, request: Schemas["TerminateContractRequest"]) =>
    send<Contract>("POST", `${contracts}/${id}/terminate`, request),

  cases: () => get<LegalCase[]>(cases),
  case: (id: string) => get<LegalCase>(`${cases}/${id}`),
  saveCase: (id: string | undefined, request: Schemas["CreateCaseRequest"]) =>
    save<LegalCase>(cases, id, request),
  addEvent: (id: string, request: Schemas["AddCaseEventRequest"]) =>
    send<LegalCase>("POST", `${cases}/${id}/events`, request),
  closeCase: (id: string, request: Schemas["CloseCaseRequest"]) =>
    send<LegalCase>("POST", `${cases}/${id}/close`, request),

  obligations: () => get<Obligation[]>(obligations),
  addObligation: (request: Schemas["CreateObligationRequest"]) =>
    save<Obligation>(obligations, undefined, request),
  updateObligation: (id: string, request: Schemas["UpdateObligationRequest"]) =>
    save<Obligation>(obligations, id, request),
  complete: (id: string, request: Schemas["CompleteObligationRequest"]) =>
    send<Obligation>("POST", `${obligations}/${id}/complete`, request),

  fees: (target: FeeTarget) => get<LegalFee[]>(`${fees}${query({ ...target })}`),
  addFee: (request: Schemas["CreateLegalFeeRequest"]) => send<LegalFee>("POST", fees, request),
  /** Up to so many days ahead, late ones included. */
  /** Without days: as far ahead as the settings say. */
  reminders: (days?: number) => get<Reminder[]>(`${root}/reminders${query({ days })}`),
};
