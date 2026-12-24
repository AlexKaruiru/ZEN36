import { get, query, send } from "../client";
import type { components } from "../schema";
import type { ApprovalStatus } from "../types";

type Schemas = components["schemas"];

export type AssetCategory = Schemas["AssetCategoryDto"];
export type DepreciationMethod = Schemas["DepreciationMethod"];
export type Asset = Schemas["AssetDto"];
export type AssetTerms = Schemas["AssetTermsRequest"];
export type AssetAccount = Schemas["AssetAccountDto"];
export type AssetTransfer = Schemas["AssetTransferDto"];
export type ScheduleRow = Schemas["ScheduleRowDto"];
export type Adjustment = Schemas["AdjustmentDto"];
export type AdjustmentKind = Schemas["AdjustmentKind"];
export type Disposal = Schemas["DisposalDto"];
export type DepreciationPreview = Schemas["DepreciationRunDto"];
/** Saved, so it has an id and a status. */
export type DepreciationRun = DepreciationPreview & { id: string; status: ApprovalStatus };

/** What is approved and then posted: the part of the address after /fa/. */
export type AssetRecordKind = "assets" | "depreciation-runs" | "adjustments" | "disposals";

const root = "/v1/fa";
const category = (code: string) => `${root}/categories/${encodeURIComponent(code)}`;

export const assetsApi = {
  accounts: () => get<AssetAccount[]>(`${root}/accounts`),

  categories: () => get<AssetCategory[]>(`${root}/categories`),
  createCategory: (request: Schemas["CreateAssetCategoryRequest"]) =>
    send<AssetCategory>("POST", `${root}/categories`, request),
  updateCategory: (code: string, request: Schemas["UpdateAssetCategoryRequest"]) =>
    send<AssetCategory>("PUT", category(code), request),
  setCategoryActive: (code: string, isActive: boolean) =>
    send<AssetCategory>("POST", `${category(code)}/${isActive ? "activate" : "deactivate"}`, {}),

  /** The whole register, also what was disposed of. */
  assets: () => get<Asset[]>(`${root}/assets${query({ includeDisposed: true })}`),
  asset: (id: string) => get<Asset>(`${root}/assets/${id}`),
  createAsset: (request: Schemas["CreateAssetRequest"]) => send<Asset>("POST", `${root}/assets`, request),
  /** Cost and dates, until it is posted. It needs approval again. */
  correctAsset: (id: string, terms: AssetTerms) => send<Asset>("PUT", `${root}/assets/${id}/terms`, terms),
  updateAsset: (id: string, request: Schemas["UpdateAssetDetailsRequest"]) =>
    send<Asset>("PUT", `${root}/assets/${id}/details`, request),
  /** Depreciation still to come, month by month. */
  schedule: (id: string) => get<ScheduleRow[]>(`${root}/assets/${id}/schedule${query({ months: 600 })}`),
  transfers: (id: string) => get<AssetTransfer[]>(`${root}/assets/${id}/transfers`),
  transfer: (id: string, request: Schemas["TransferAssetRequest"]) =>
    send<Asset>("POST", `${root}/assets/${id}/transfers`, request),

  /** Newest first, without their lines. */
  runs: () => get<DepreciationRun[]>(`${root}/depreciation-runs`),
  run: (id: string) => get<DepreciationRun>(`${root}/depreciation-runs/${id}`),
  /** Without a month: the next one that is due. */
  previewRun: (month?: string) =>
    get<DepreciationPreview>(`${root}/depreciation-runs/preview${query({ month })}`),
  createRun: (month: string) => send<DepreciationRun>("POST", `${root}/depreciation-runs`, { month }),

  adjustments: (assetId?: string) => get<Adjustment[]>(`${root}/adjustments${query({ assetId })}`),
  adjustment: (id: string) => get<Adjustment>(`${root}/adjustments/${id}`),
  createAdjustment: (request: Schemas["CreateAdjustmentRequest"]) =>
    send<Adjustment>("POST", `${root}/adjustments`, request),

  disposals: () => get<Disposal[]>(`${root}/disposals`),
  disposal: (id: string) => get<Disposal>(`${root}/disposals/${id}`),
  createDisposal: (request: Schemas["CreateDisposalRequest"]) =>
    send<Disposal>("POST", `${root}/disposals`, request),

  decide: (kind: AssetRecordKind, id: string, decision: "approve" | "reject", remarks: string | null) =>
    send<{ postingError: string | null }>("POST", `${root}/${kind}/${id}/${decision}`, { remarks }),
  /** Once more to the ledger, after it refused. */
  post: (kind: AssetRecordKind, id: string) =>
    send<{ postingError: string | null }>("POST", `${root}/${kind}/${id}/post`, {}),
};
