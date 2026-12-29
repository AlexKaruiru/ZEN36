import { get, send } from "../client";
import type { components } from "../schema";

type Schemas = components["schemas"];

export type ConnectedApp = Schemas["ConnectedAppDto"];
export type AppKey = Schemas["AppKeyDto"];
export type AppDetails = Schemas["ChangeConnectedAppRequest"];

const base = "/v1/iam/apps";

/** Other systems that call ZEN36 with a key of their own. */
export const appsApi = {
  list: () => get<ConnectedApp[]>(base),
  one: (id: string) => get<ConnectedApp>(`${base}/${id}`),
  create: (request: Schemas["CreateConnectedAppRequest"]) => send<ConnectedApp>("POST", base, request),
  change: (id: string, request: AppDetails) => send<ConnectedApp>("PUT", `${base}/${id}`, request),
  decide: (id: string, decision: "approve" | "reject", remarks: string | null) =>
    send<ConnectedApp>("POST", `${base}/${id}/${decision}`, { remarks }),
  setActive: (id: string, isActive: boolean) =>
    send<ConnectedApp>("POST", `${base}/${id}/active`, { isActive }),
  /** The answer has the whole key, this once. */
  makeKey: (id: string, validDays: number) =>
    send<Schemas["NewAppKeyDto"]>("POST", `${base}/${id}/keys`, { validDays }),
  revokeKey: (id: string, keyId: string) =>
    send<ConnectedApp>("POST", `${base}/${id}/keys/${keyId}/revoke`, {}),
};
