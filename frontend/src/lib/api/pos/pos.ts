import { get, query, send } from "../client";
import type { components } from "../schema";

type Schemas = components["schemas"];

export type PaymentMethod = Schemas["PaymentMethodDto"];
export type PaymentKind = Schemas["PaymentKind"];
export type Till = Schemas["TillDto"];
export type TillCatalog = Schemas["TillCatalogDto"];
export type Shift = Schemas["ShiftDto"];
export type Sale = Schemas["SaleDto"];

const methods = "/v1/pos/payment-methods";
const tills = "/v1/pos/tills";
const shifts = "/v1/pos/shifts";
const sales = "/v1/pos/sales";

export const posApi = {
  methods: () => get<PaymentMethod[]>(methods),
  createMethod: (request: Schemas["CreatePaymentMethodRequest"]) =>
    send<PaymentMethod>("POST", methods, request),
  setMethodActive: (code: string, isActive: boolean) =>
    send<PaymentMethod>("POST", `${methods}/${encodeURIComponent(code)}/active`, { isActive }),

  tills: () => get<Till[]>(tills),
  createTill: (request: Schemas["CreateTillRequest"]) => send<Till>("POST", tills, request),
  setTillActive: (code: string, isActive: boolean) =>
    send<Till>("POST", `${tills}/${encodeURIComponent(code)}/active`, { isActive }),
  /** What the till can sell: items with stock and last price, and the tax codes. */
  catalog: (tillCode: string) => get<TillCatalog>(`${tills}/${encodeURIComponent(tillCode)}/catalog`),

  /** The newest 500; without "see all shifts" only the user's own. */
  shifts: (openOnly = false) => get<Shift[]>(`${shifts}${query({ openOnly })}`),
  shift: (id: string) => get<Shift>(`${shifts}/${id}`),
  openShift: (request: Schemas["OpenShiftRequest"]) => send<Shift>("POST", shifts, request),
  closeShift: (id: string, request: Schemas["CloseShiftRequest"]) =>
    send<Shift>("POST", `${shifts}/${id}/close`, request),
  /** Once more to the ledger and stock, after either refused. */
  postShift: (id: string) => send<Shift>("POST", `${shifts}/${id}/post`, {}),
  shiftSales: (id: string) => get<Sale[]>(`${shifts}/${id}/sales`),

  /** Sending the same clientReference again returns the first sale: safe to retry when the answer got lost. */
  sell: (request: Schemas["CreateSaleRequest"]) => send<Sale>("POST", sales, request),
  voidSale: (id: string, reason: string) => send<Sale>("POST", `${sales}/${id}/void`, { reason }),
};
