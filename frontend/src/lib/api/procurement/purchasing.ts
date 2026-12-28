import { get, query, send } from "../client";
import type { components } from "../schema";
import type { Seen } from "../types";

type Schemas = components["schemas"];

export type PurchaseOrder = Schemas["PurchaseOrderDto"];
export type GoodsReceipt = Schemas["GoodsReceiptDto"];
export type SupplierInvoice = Schemas["SupplierInvoiceDto"];

const orders = "/v1/proc/purchase-orders";
const receipts = "/v1/proc/goods-receipts";
const invoices = "/v1/proc/supplier-invoices";
type Decision = "approve" | "reject";

/** Lists: the newest 500. */
export const purchasingApi = {
  orders: (state?: Schemas["OrderState"]) => get<PurchaseOrder[]>(`${orders}${query({ state })}`),
  order: (id: string) => get<PurchaseOrder>(`${orders}/${id}`),
  createOrder: (request: Schemas["CreatePurchaseOrderRequest"]) =>
    send<PurchaseOrder>("POST", orders, request),
  /** While it waits for approval. */
  correctOrder: (id: string, request: Schemas["CreatePurchaseOrderRequest"]) =>
    send<PurchaseOrder>("PUT", `${orders}/${id}`, request),
  decideOrder: ({ id, changedAt }: Seen, decision: Decision, remarks: string | null) =>
    send<PurchaseOrder>("POST", `${orders}/${id}/${decision}`, { remarks, changedAt }),
  /** close: no more is expected. cancel: only while nothing has come in. */
  endOrder: (id: string, how: "close" | "cancel") =>
    send<PurchaseOrder>("POST", `${orders}/${id}/${how}`, {}),

  receipts: (orderId?: string) => get<GoodsReceipt[]>(`${receipts}${query({ orderId })}`),
  receipt: (id: string) => get<GoodsReceipt>(`${receipts}/${id}`),
  createReceipt: (request: Schemas["CreateGoodsReceiptRequest"]) =>
    send<GoodsReceipt>("POST", receipts, request),
  decideReceipt: (id: string, decision: Decision, remarks: string | null) =>
    send<GoodsReceipt>("POST", `${receipts}/${id}/${decision}`, { remarks }),
  /** Once more to inventory, after it refused. */
  postReceipt: (id: string) => send<GoodsReceipt>("POST", `${receipts}/${id}/post`, {}),

  invoices: (orderId?: string) => get<SupplierInvoice[]>(`${invoices}${query({ orderId })}`),
  invoice: (id: string) => get<SupplierInvoice>(`${invoices}/${id}`),
  createInvoice: (request: Schemas["CreateSupplierInvoiceRequest"]) =>
    send<SupplierInvoice>("POST", invoices, request),
};
