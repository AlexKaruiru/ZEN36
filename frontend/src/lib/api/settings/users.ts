import { get, query, send } from "../client";
import type { components } from "../schema";

type Schemas = components["schemas"];

export type User = Schemas["UserDto"];
export type Role = Schemas["RoleDto"];
export type SecurityEvent = Schemas["SecurityEventDto"];

const users = "/v1/iam/users";
const roles = "/v1/iam/roles";
const act = (id: string, action: string, body: unknown = {}) =>
  send<User>("POST", `${users}/${id}/${action}`, body);

export const usersApi = {
  list: () => get<User[]>(users),
  one: (id: string) => get<User>(`${users}/${id}`),
  create: (request: Schemas["CreateUserRequest"]) => send<User>("POST", users, request),
  setRoles: (id: string, roleCodes: string[]) => act(id, "roles", { roleCodes }),
  decide: (id: string, decision: "approve" | "reject", remarks: string | null) =>
    act(id, decision, { remarks }),
  lock: (id: string, reason: string) => act(id, "lock", { reason }),
  unlock: (id: string) => act(id, "unlock"),
  setDisabled: (id: string, disabled: boolean) => act(id, disabled ? "disable" : "enable"),
  resetPassword: (id: string, temporaryPassword: string) => act(id, "reset-password", { temporaryPassword }),
  endSessions: (id: string) => act(id, "revoke-sessions"),
  setNeverExpires: (id: string, neverExpires: boolean) => act(id, "password-never-expires", { neverExpires }),
  /** The newest first. */
  events: (userId: string) => securityEvents({ userId, take: 100 }),
};

/** `from` and `to` are moments, not days; `to` itself does not count. */
export const securityEvents = (filter: { userId?: string; from?: string; to?: string; take: number }) =>
  get<SecurityEvent[]>(`/v1/iam/security-events${query(filter)}`);

export const rolesApi = {
  list: () => get<Role[]>(roles),
  one: (id: string) => get<Role>(`${roles}/${id}`),
  create: (request: Schemas["CreateRoleRequest"]) => send<Role>("POST", roles, request),
  setPermissions: (id: string, permissions: string[]) =>
    send<Role>("POST", `${roles}/${id}/permissions`, { permissions }),
  decide: (id: string, decision: "approve" | "reject", remarks: string | null) =>
    send<Role>("POST", `${roles}/${id}/${decision}`, { remarks }),
  /** Every one a role can give here: those of the client's modules. */
  permissions: () => get<Schemas["PermissionDto"][]>("/v1/iam/permissions"),
};
