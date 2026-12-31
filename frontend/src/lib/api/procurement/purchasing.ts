import { get, query, send } from "../client";
import type { components } from "../schema";
import type { Seen } from "../types";

type Schemas = components["schemas"];

export type PurchaseOrder = Schemas["PurchaseOrderDto"];
export type GoodsReceipt = Schemas["GoodsReceiptDto"];
export type SupplierInvoice = Schemas["SupplierInvoiceDto"];
export type PurchaseReturn = Schemas["PurchaseReturnDto"];
export type LandedCost = Schemas["LandedCostDto"];
export type LandedCostItem = Schemas["LandedCostItemDto"];
export type LandedCostRequest = Schemas["CreateLandedCostRequest"];
export type CostBasis = Schemas["CostBasis"];
export type Shipment = Schemas["ShipmentDto"];
export type ShipmentSummary = Schemas["ShipmentSummaryDto"];
export type ShipmentRequest = Schemas["SaveShipmentRequest"];

const orders = "/v1/proc/purchase-orders";
const receipts = "/v1/proc/goods-receipts";
const invoices = "/v1/proc/supplier-invoices";
const returns = "/v1/proc/returns";
const landedCosts = "/v1/proc/landed-costs";
const shipments = "/v1/proc/shipments";
type Decision = "approve" | "reject";

/** Lists: the newest 500. */
export const purchasingApi = {
  /** Names only, for users who may see neither the ledger nor the inventory. */
  choices: () => get<Schemas["PurchaseChoicesDto"]>("/v1/proc/choices"),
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

  returns: (orderId?: string) => get<PurchaseReturn[]>(`${returns}${query({ orderId })}`),
  purchaseReturn: (id: string) => get<PurchaseReturn>(`${returns}/${id}`),
  createReturn: (request: Schemas["CreatePurchaseReturnRequest"]) =>
    send<PurchaseReturn>("POST", returns, request),
  decideReturn: (id: string, decision: Decision, remarks: string | null) =>
    send<PurchaseReturn>("POST", `${returns}/${id}/${decision}`, { remarks }),
  /** Once more to inventory and payables, after one of them refused. */
  postReturn: (id: string) => send<PurchaseReturn>("POST", `${returns}/${id}/post`, {}),

  landedCosts: () => get<LandedCost[]>(landedCosts),
  landedCost: (id: string) => get<LandedCost>(`${landedCosts}/${id}`),
  /** What each item would cost; saves nothing. */
  previewLandedCost: (request: LandedCostRequest) =>
    send<LandedCostItem[]>("POST", `${landedCosts}/preview`, request),
  createLandedCost: (request: LandedCostRequest) => send<LandedCost>("POST", landedCosts, request),
  decideLandedCost: (id: string, decision: Decision, remarks: string | null) =>
    send<LandedCost>("POST", `${landedCosts}/${id}/${decision}`, { remarks }),
  /** Once more to inventory, after it refused. */
  postLandedCost: (id: string) => send<LandedCost>("POST", `${landedCosts}/${id}/post`, {}),

  shipments: () => get<ShipmentSummary[]>(shipments),
  shipment: (id: string) => get<Shipment>(`${shipments}/${id}`),
  createShipment: (request: ShipmentRequest) => send<Shipment>("POST", shipments, request),
  changeShipment: (id: string, request: ShipmentRequest) =>
    send<Shipment>("PUT", `${shipments}/${id}`, request),
  endShipment: (id: string, how: "close" | "reopen") =>
    send<Shipment>("POST", `${shipments}/${id}/${how}`, {}),
};
