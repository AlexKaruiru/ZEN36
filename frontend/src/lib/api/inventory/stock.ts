import { get, query, send } from "../client";
import type { components } from "../schema";
import type { Seen } from "../types";

type Schemas = components["schemas"];

export type Item = Schemas["ItemDto"];
export type ItemGroup = Schemas["ItemGroupDto"];
export type Warehouse = Schemas["WarehouseDto"];
export type StockAccount = Schemas["StockAccountDto"];
export type AnyStockKind = Schemas["StockDocumentKind"];
/** Those entered in Inventory; a cost change comes from a landed cost in Procurement. */
export type StockKind = Exclude<AnyStockKind, "CostChange">;
export type StockDocument = Schemas["StockDocumentDto"];
export type StockBalance = Schemas["StockBalanceDto"];
export type StockMove = Schemas["StockMoveDto"];
export type BatchOnHand = Schemas["BatchOnHandDto"];
export type BatchMove = Schemas["BatchMoveDto"];
export type ReorderRow = Schemas["ReorderRowDto"];

const items = "/v1/inv/items";
const groups = "/v1/inv/item-groups";
const warehouses = "/v1/inv/warehouses";
const documents = "/v1/inv/stock-documents";
const one = (list: string, code: string) => `${list}/${encodeURIComponent(code)}`;

export interface BalanceFilter {
  itemCode?: string;
  warehouseCode?: string;
  includeZero?: boolean;
}

export interface BatchFilter extends BalanceFilter {
  /** Only what expires within so many days, expired included. */
  expiringInDays?: number;
}

export const stockApi = {
  /** Also those no longer in use. */
  items: () => get<Item[]>(`${items}?includeInactive=true`),
  createItem: (request: Schemas["CreateItemRequest"]) => send<Item>("POST", items, request),
  updateItem: (code: string, request: Schemas["UpdateItemRequest"]) =>
    send<Item>("PUT", one(items, code), request),
  /** Group, price, tax, barcodes and packs: all of it, what is left out is gone. */
  setSelling: (code: string, request: Schemas["ItemSellingRequest"]) =>
    send<Item>("PUT", `${one(items, code)}/selling`, request),
  groups: () => get<ItemGroup[]>(groups),
  createGroup: (request: Schemas["CreateItemGroupRequest"]) => send<ItemGroup>("POST", groups, request),
  updateGroup: (code: string, request: Schemas["UpdateItemGroupRequest"]) =>
    send<ItemGroup>("PUT", one(groups, code), request),
  taxCodes: () => get<Schemas["ItemTaxCodeDto"][]>("/v1/inv/tax-codes"),
  /** Oldest first, at most 5000. */
  moves: (code: string, filter: { warehouseCode: string; start: string; end: string }) =>
    get<StockMove[]>(`${one(items, code)}/moves${query(filter)}`),

  warehouses: () => get<Warehouse[]>(warehouses),
  createWarehouse: (request: Schemas["CreateWarehouseRequest"]) =>
    send<Warehouse>("POST", warehouses, request),
  updateWarehouse: (code: string, request: Schemas["UpdateWarehouseRequest"]) =>
    send<Warehouse>("PUT", one(warehouses, code), request),

  accounts: () => get<StockAccount[]>("/v1/inv/accounts"),
  balances: (filter: BalanceFilter) => get<StockBalance[]>(`/v1/inv/balances${query({ ...filter })}`),
  /** What expires first at the top. */
  batches: (filter: BatchFilter) => get<BatchOnHand[]>(`/v1/inv/batches${query({ ...filter })}`),
  /** Where a batch came from and where it went, oldest first. */
  batchMoves: (itemCode: string, batch: string) =>
    get<BatchMove[]>(`/v1/inv/batch-moves${query({ itemCode, batch })}`),
  reorder: () => get<ReorderRow[]>("/v1/inv/reorder"),

  /** The newest 500. */
  documents: (kind?: AnyStockKind) => get<StockDocument[]>(`${documents}${query({ kind })}`),
  document: (id: string) => get<StockDocument>(`${documents}/${id}`),
  createDocument: (request: Schemas["CreateStockDocumentRequest"]) =>
    send<StockDocument>("POST", documents, request),
  /** While it waits for approval; the kind stays. */
  correctDocument: (id: string, request: Schemas["CreateStockDocumentRequest"]) =>
    send<StockDocument>("PUT", `${documents}/${id}`, request),
  decideDocument: ({ id, changedAt }: Seen, decision: "approve" | "reject", remarks: string | null) =>
    send<StockDocument>("POST", `${documents}/${id}/${decision}`, { remarks, changedAt }),
  /** Once more to the ledger, after it refused. */
  postDocument: (id: string) => send<StockDocument>("POST", `${documents}/${id}/post`, {}),
};
