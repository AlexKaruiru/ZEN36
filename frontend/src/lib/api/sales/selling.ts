import { get, query, send } from "../client";
import type { components } from "../schema";
import type { Seen } from "../types";

type Schemas = components["schemas"];

export type SalesOrder = Schemas["SalesOrderDto"];
/** The customer's credit and the stock for an order. */
export type OrderChecks = Schemas["SalesOrderChecksDto"];
export type Delivery = Schemas["DeliveryDto"];
export type SalesInvoice = Schemas["SalesInvoiceDto"];
/** Names only, for users who may see neither the ledger nor the inventory. */
export type SalesChoices = Schemas["SalesChoicesDto"];
export type SalesReturn = Schemas["SalesReturnDto"];

const orders = "/v1/sales/sales-orders";
const deliveries = "/v1/sales/deliveries";
const invoices = "/v1/sales/sales-invoices";
const returns = "/v1/sales/returns";
type Decision = "approve" | "reject";

/** Lists: the newest 500. */
export const sellingApi = {
  choices: () => get<SalesChoices>("/v1/sales/choices"),
  orders: (state?: Schemas["OrderState"]) => get<SalesOrder[]>(`${orders}${query({ state })}`),
  order: (id: string) => get<SalesOrder>(`${orders}/${id}`),
  createOrder: (request: Schemas["CreateSalesOrderRequest"]) => send<SalesOrder>("POST", orders, request),
  /** While it waits for approval. */
  correctOrder: (id: string, request: Schemas["CreateSalesOrderRequest"]) =>
    send<SalesOrder>("PUT", `${orders}/${id}`, request),
  checks: (id: string) => get<OrderChecks>(`${orders}/${id}/checks`),
  /** allowOverCredit: the customer owes too much or pays too late, and the approver lets it go on. */
  approveOrder: ({ id, changedAt }: Seen, remarks: string | null, allowOverCredit: boolean) =>
    send<SalesOrder>("POST", `${orders}/${id}/approve`, { remarks, changedAt, allowOverCredit }),
  rejectOrder: ({ id, changedAt }: Seen, remarks: string | null) =>
    send<SalesOrder>("POST", `${orders}/${id}/reject`, { remarks, changedAt }),
  /** close: no more is delivered. cancel: only while nothing has gone out. */
  endOrder: (id: string, how: "close" | "cancel") => send<SalesOrder>("POST", `${orders}/${id}/${how}`, {}),

  deliveries: (orderId?: string) => get<Delivery[]>(`${deliveries}${query({ orderId })}`),
  delivery: (id: string) => get<Delivery>(`${deliveries}/${id}`),
  createDelivery: (request: Schemas["CreateDeliveryRequest"]) => send<Delivery>("POST", deliveries, request),
  decideDelivery: (id: string, decision: Decision, remarks: string | null) =>
    send<Delivery>("POST", `${deliveries}/${id}/${decision}`, { remarks }),
  /** Once more to inventory, after it refused. */
  postDelivery: (id: string) => send<Delivery>("POST", `${deliveries}/${id}/post`, {}),

  invoices: (orderId?: string) => get<SalesInvoice[]>(`${invoices}${query({ orderId })}`),
  invoice: (id: string) => get<SalesInvoice>(`${invoices}/${id}`),
  createInvoice: (request: Schemas["CreateSalesInvoiceRequest"]) =>
    send<SalesInvoice>("POST", invoices, request),

  returns: (orderId?: string) => get<SalesReturn[]>(`${returns}${query({ orderId })}`),
  salesReturn: (id: string) => get<SalesReturn>(`${returns}/${id}`),
  createReturn: (request: Schemas["CreateSalesReturnRequest"]) => send<SalesReturn>("POST", returns, request),
  decideReturn: (id: string, decision: Decision, remarks: string | null) =>
    send<SalesReturn>("POST", `${returns}/${id}/${decision}`, { remarks }),
  /** Once more to receivables and inventory, after one of them refused. */
  postReturn: (id: string) => send<SalesReturn>("POST", `${returns}/${id}/post`, {}),
};
