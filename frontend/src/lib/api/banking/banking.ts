import { get, query, send } from "../client";
import type { components } from "../schema";

type Schemas = components["schemas"];

export type Choices = Schemas["BankingChoicesDto"];
export type BranchMap = Schemas["BranchMapDto"];
export type RoleMap = Schemas["RoleMapDto"];
export type GlMap = Schemas["GlMapDto"];
export type CoreUser = Schemas["CoreUserDto"];
export type AccessRequest = Schemas["AccessRequestDto"];
export type AccessKind = AccessRequest["kind"];
export type SyncResult = Schemas["AccessSyncDto"];
export type GlDay = Schemas["GlDayDto"];
export type GlBatch = Schemas["GlBatchDto"];
export type NewGlLine = Schemas["GlLineInput"];

const root = "/v1/bnk";
const maps = `${root}/maps`;
const access = `${root}/access`;
const request = (number: string) => `${access}/requests/${encodeURIComponent(number)}`;
const gl = `${root}/gl`;

export const bankingApi = {
  choices: () => get<Choices>(`${root}/choices`),

  branchMaps: () => get<BranchMap[]>(`${maps}/branches`),
  setBranchMap: (map: Schemas["BranchMapRequest"]) => send<BranchMap>("PUT", `${maps}/branches`, map),
  roleMaps: () => get<RoleMap[]>(`${maps}/roles`),
  setRoleMap: (map: Schemas["RoleMapRequest"]) => send<RoleMap>("PUT", `${maps}/roles`, map),
  glMaps: () => get<GlMap[]>(`${maps}/gl`),
  setGlMap: (map: Schemas["GlMapRequest"]) => send<GlMap>("PUT", `${maps}/gl`, map),
  removeMap: (kind: "branches" | "roles" | "gl", id: string) =>
    send<void>("DELETE", `${maps}/${kind}/${id}`, undefined),

  users: () => get<CoreUser[]>(`${access}/users`),
  addUser: (user: Schemas["RegisterCoreUserRequest"]) => send<CoreUser>("POST", `${access}/users`, user),
  /** Raises requests for joiners, movers and leavers of today. */
  sync: () => send<SyncResult>("POST", `${access}/sync`, undefined),
  requests: () => get<AccessRequest[]>(`${access}/requests`),
  raise: (body: Schemas["RaiseAccessRequest"]) => send<AccessRequest>("POST", `${access}/requests`, body),
  approve: (number: string) => send<AccessRequest>("POST", `${request(number)}/approve`, undefined),
  reject: (number: string, reason: string) =>
    send<AccessRequest>("POST", `${request(number)}/reject`, { reason }),
  retry: (number: string) => send<AccessRequest>("POST", `${request(number)}/retry`, undefined),
  /** Sends everything approved to core banking. */
  process: () => send<Schemas["AccessProcessDto"]>("POST", `${access}/process`, undefined),

  days: (from: string, to: string) => get<GlDay[]>(`${gl}${query({ from, to })}`),
  day: (date: string) => get<GlBatch>(`${gl}/${date}`),
  importDay: (businessDate: string, lines: NewGlLine[]) => send<GlBatch>("POST", gl, { businessDate, lines }),
  removeDay: (date: string) => send<void>("DELETE", `${gl}/${date}`, undefined),
  postDay: (date: string) => send<GlBatch>("POST", `${gl}/${date}/post`, undefined),
};
