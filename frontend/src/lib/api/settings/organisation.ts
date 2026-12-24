import { get, send } from "../client";
import type { components } from "../schema";

type Schemas = components["schemas"];

export type OrgUnit = Schemas["OrgUnitDto"];
export type Company = Schemas["CompanyDto"];
export type UserScope = Schemas["UserScopeDto"];

const units = "/v1/iam/org-units";
const company = "/v1/iam/company";
const scope = (userId: string) => `/v1/iam/users/${userId}/scope`;

export const organisationApi = {
  list: () => get<OrgUnit[]>(units),
  create: (request: Schemas["CreateOrgUnitRequest"]) => send<OrgUnit>("POST", units, request),
  rename: (id: string, name: string) => send<OrgUnit>("POST", `${units}/${id}/rename`, { name }),
  setActive: (id: string, isActive: boolean) => send<OrgUnit>("POST", `${units}/${id}/active`, { isActive }),
  /** What documents print about the client. */
  company: () => get<Company>(company),
  setCompany: (request: Schemas["SetCompanyRequest"]) => send<Company>("PUT", company, request),
  scopeOf: (userId: string) => get<UserScope>(scope(userId)),
  /** None = every unit. */
  setScope: (userId: string, unitCodes: string[]) => send<UserScope>("POST", scope(userId), { unitCodes }),
};
