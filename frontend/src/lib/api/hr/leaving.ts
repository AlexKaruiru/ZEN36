import { get, send } from "../client";
import type { components } from "../schema";

type Schemas = components["schemas"];

export type Leaving = Schemas["LeavingDto"];
export type LeavingRow = Schemas["LeavingRowDto"];
export type LeavingReason = Schemas["LeavingReason"];
export type LeavingState = Schemas["LeavingState"];
export type LeavingSetup = Schemas["LeavingSetupDto"];
export type ClearanceItem = Schemas["ClearanceItemDto"];
export type ClearanceCheck = Schemas["ClearanceCheckDto"];
export type ClearanceState = Schemas["ClearanceState"];

const root = "/v1/hr/leaving";
const one = (id: string) => `${root}/${id}`;

export const leavingApi = {
  setup: () => get<LeavingSetup>(`${root}/setup`),
  setChecks: (checks: ClearanceCheck[]) => send<LeavingSetup>("PUT", `${root}/setup`, { checks }),

  list: () => get<LeavingRow[]>(root),
  get: (id: string) => get<Leaving>(one(id)),
  enter: (request: Schemas["EnterNoticeRequest"]) => send<Leaving>("POST", root, request),
  change: (id: string, request: Schemas["ChangeNoticeRequest"]) => send<Leaving>("PUT", one(id), request),
  withdraw: (id: string, reason: string) => send<Leaving>("POST", `${one(id)}/withdraw`, { reason }),

  addItem: (id: string, item: ClearanceCheck) => send<Leaving>("POST", `${one(id)}/items`, item),
  decide: (id: string, itemId: string, request: Schemas["DecideClearanceRequest"]) =>
    send<Leaving>("PUT", `${one(id)}/items/${itemId}`, request),
  clear: (id: string) => send<Leaving>("POST", `${one(id)}/clear`, {}),
  /** One payroll run per month held; they wait for approval. */
  finalPay: (id: string, payDate: string) => send<Leaving>("POST", `${one(id)}/final-pay`, { payDate }),
};
