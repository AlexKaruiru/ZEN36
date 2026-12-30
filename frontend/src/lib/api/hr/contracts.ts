import { get, query, send } from "../client";
import type { components } from "../schema";
import type { Employee } from "./payroll";

type Schemas = components["schemas"];

export type StaffContract = Schemas["StaffContractDto"];
export type StaffContracts = Schemas["StaffContractsDto"];
export type StaffContractKind = Schemas["StaffContractKind"];
export type StaffContractState = Schemas["StaffContractState"];
export type SuspensionRow = Schemas["SuspensionRowDto"];
export type Suspension = Schemas["SuspensionDto"];
export type SuspensionState = Schemas["SuspensionState"];
export type SuspensionOutcome = Schemas["SuspensionOutcome"];

const contracts = "/v1/hr/contracts";
const suspensions = "/v1/hr/suspensions";

export const contractsApi = {
  list: () => get<StaffContracts>(contracts),
  of: (employee: string) => get<StaffContracts>(`${contracts}${query({ employee })}`),
  /** The first contract, or the next one: a renewal or new terms. */
  add: (request: Schemas["AddStaffContractRequest"]) => send<StaffContract>("POST", contracts, request),
  change: (id: string, request: Schemas["ChangeStaffContractRequest"]) =>
    send<StaffContract>("PUT", `${contracts}/${id}`, request),
  /** The probation is passed. */
  confirm: (id: string, confirmedOn: string) =>
    send<StaffContract>("POST", `${contracts}/${id}/confirm`, { confirmedOn }),
  cancel: (id: string, reason: string) =>
    send<StaffContract>("POST", `${contracts}/${id}/cancel`, { reason }),

  /** Somebody who left comes back, with a new staff number. */
  rehire: (code: string, request: Schemas["RehireRequest"]) =>
    send<Employee>("POST", `/v1/hr/employees/${encodeURIComponent(code)}/rehire`, request),
};

export const suspensionsApi = {
  list: () => get<SuspensionRow[]>(suspensions),
  get: (id: string) => get<Suspension>(`${suspensions}/${id}`),
  suspend: (request: Schemas["SuspendRequest"]) => send<Suspension>("POST", suspensions, request),
  change: (id: string, request: Schemas["ChangeSuspensionRequest"]) =>
    send<Suspension>("PUT", `${suspensions}/${id}`, request),
  end: (id: string, request: Schemas["EndSuspensionRequest"]) =>
    send<Suspension>("POST", `${suspensions}/${id}/end`, request),
  cancel: (id: string, reason: string) => send<Suspension>("POST", `${suspensions}/${id}/cancel`, { reason }),
};
