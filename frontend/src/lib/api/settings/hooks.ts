import { get, send } from "../client";
import type { components } from "../schema";

type Schemas = components["schemas"];

export type ImportTarget = Schemas["ImportTargetDto"];
export type ImportHook = Schemas["ImportHookDto"];
export type HookField = Schemas["ImportHookField"];
export type SaveHook = Schemas["SaveImportHookRequest"];
export type HookTrial = Schemas["ImportHookTrialDto"];
export type Delivery = Schemas["ImportDeliveryDto"];
export type DeliveryStatus = Schemas["ImportDeliveryStatus"];

const base = (app: string) => `/v1/iam/apps/${app}/hooks`;

/** Addresses where other systems send records for our lists. */
export const hooksApi = {
  targets: () => get<ImportTarget[]>("/v1/iam/import-targets"),
  list: (app: string) => get<ImportHook[]>(base(app)),
  create: (app: string, request: SaveHook) => send<ImportHook>("POST", base(app), request),
  change: (app: string, id: string, request: SaveHook) =>
    send<ImportHook>("PUT", `${base(app)}/${id}`, request),
  /** Reads an example and checks it; saves nothing. */
  tryOut: (app: string, request: Schemas["TryImportHookRequest"]) =>
    send<HookTrial>("POST", `${base(app)}/try`, request),
  deliveries: (app: string, id: string) => get<Delivery[]>(`${base(app)}/${id}/deliveries`),
  delivery: (app: string, id: string, delivery: string) =>
    get<Schemas["ImportDeliveryDetailDto"]>(`${base(app)}/${id}/deliveries/${delivery}`),
  handle: (app: string, id: string, delivery: string, what: "retry" | "dismiss") =>
    send<Delivery>("POST", `${base(app)}/${id}/deliveries/${delivery}/${what}`, {}),
};
