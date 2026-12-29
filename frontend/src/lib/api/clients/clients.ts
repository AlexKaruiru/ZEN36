import { get, send } from "../client";
import type { components } from "../schema";

type Schemas = components["schemas"];

export type Client = Schemas["ClientDto"];
export type ClientSummary = Schemas["ClientSummaryDto"];
export type ClientSetup = Schemas["ClientSetup"];
export type ClientStage = Schemas["ClientStage"];
export type ClientOptions = Schemas["ClientOptionsDto"];
export type SoldModule = Schemas["SoldModule"];

const base = "/v1/clients";

/** Our own clients; only our office has this module. */
export const clientsApi = {
  list: () => get<ClientSummary[]>(base),
  options: () => get<ClientOptions>(`${base}/options`),
  one: (id: string) => get<Client>(`${base}/${id}`),
  create: (request: Schemas["CreateClientRequest"]) => send<Client>("POST", base, request),
  change: (id: string, request: Schemas["ChangeClientRequest"]) =>
    send<Client>("PUT", `${base}/${id}`, request),
  settings: (id: string) => get<Schemas["ClientSettingsDto"]>(`${base}/${id}/settings`),
};
