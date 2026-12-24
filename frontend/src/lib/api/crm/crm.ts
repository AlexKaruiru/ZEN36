import { get, query, send } from "../client";
import type { components } from "../schema";

type Schemas = components["schemas"];

export type CrmAccount = Schemas["CrmAccountDto"];
export type Contact = Schemas["CrmContactDto"];
export type Lead = Schemas["LeadDto"];
export type Opportunity = Schemas["OpportunityDto"];
export type PipelineRow = Schemas["PipelineRowDto"];
export type Activity = Schemas["ActivityDto"];
export type Ticket = Schemas["TicketDto"];
export type Stage = Opportunity["stage"];

/** One of them: the record that activities are about. */
export type About = Pick<Activity, "leadId" | "accountId" | "opportunityId">;

const root = "/v1/crm";
/** Changes an existing record, or adds one. */
const save = <T>(path: string, id: string | undefined, request: unknown) =>
  id ? send<T>("PUT", `${path}/${id}`, request) : send<T>("POST", path, request);

const accounts = `${root}/accounts`;
const contacts = `${root}/contacts`;
const leads = `${root}/leads`;
const opportunities = `${root}/opportunities`;
const activities = `${root}/activities`;
const tickets = `${root}/tickets`;

export const crmApi = {
  choices: () => get<Schemas["CrmChoicesDto"]>(`${root}/choices`),

  accounts: () => get<CrmAccount[]>(accounts),
  account: (id: string) => get<CrmAccount>(`${accounts}/${id}`),
  saveAccount: (id: string | undefined, request: Schemas["CreateCrmAccountRequest"]) =>
    save<CrmAccount>(accounts, id, request),
  contacts: (accountId: string) => get<Contact[]>(`${contacts}${query({ accountId })}`),
  addContact: (request: Schemas["CreateCrmContactRequest"]) => save<Contact>(contacts, undefined, request),
  updateContact: (id: string, request: Schemas["UpdateCrmContactRequest"]) =>
    save<Contact>(contacts, id, request),

  leads: () => get<Lead[]>(leads),
  lead: (id: string) => get<Lead>(`${leads}/${id}`),
  saveLead: (id: string | undefined, request: Schemas["CreateLeadRequest"]) => save<Lead>(leads, id, request),
  qualify: (id: string) => send<Lead>("POST", `${leads}/${id}/qualify`, {}),
  disqualify: (id: string, reason: string) => send<Lead>("POST", `${leads}/${id}/disqualify`, { reason }),
  convert: (id: string, request: Schemas["ConvertLeadRequest"]) =>
    send<Lead>("POST", `${leads}/${id}/convert`, request),

  opportunities: (accountId?: string) => get<Opportunity[]>(`${opportunities}${query({ accountId })}`),
  opportunity: (id: string) => get<Opportunity>(`${opportunities}/${id}`),
  addOpportunity: (request: Schemas["CreateOpportunityRequest"]) =>
    save<Opportunity>(opportunities, undefined, request),
  updateOpportunity: (id: string, request: Schemas["UpdateOpportunityRequest"]) =>
    save<Opportunity>(opportunities, id, request),
  moveStage: (id: string, request: Schemas["MoveStageRequest"]) =>
    send<Opportunity>("POST", `${opportunities}/${id}/stage`, request),
  win: (id: string, note: string | null) => send<Opportunity>("POST", `${opportunities}/${id}/win`, { note }),
  lose: (id: string, reason: string) => send<Opportunity>("POST", `${opportunities}/${id}/lose`, { reason }),
  pipeline: () => get<PipelineRow[]>(`${opportunities}/pipeline`),

  /** Of one record, or all. */
  activities: (about: About = {}) =>
    get<Activity[]>(
      `${activities}${query({
        leadId: about.leadId ?? undefined,
        accountId: about.accountId ?? undefined,
        opportunityId: about.opportunityId ?? undefined,
      })}`,
    ),
  addActivity: (request: Schemas["CreateActivityRequest"]) => save<Activity>(activities, undefined, request),
  updateActivity: (id: string, request: Schemas["UpdateActivityRequest"]) =>
    save<Activity>(activities, id, request),
  completeActivity: (id: string, request: Schemas["CompleteActivityRequest"]) =>
    send<Activity>("POST", `${activities}/${id}/complete`, request),

  tickets: (accountId?: string) => get<Ticket[]>(`${tickets}${query({ accountId })}`),
  ticket: (id: string) => get<Ticket>(`${tickets}/${id}`),
  addTicket: (request: Schemas["CreateTicketRequest"]) => save<Ticket>(tickets, undefined, request),
  assign: (id: string, assignedTo: string) => send<Ticket>("POST", `${tickets}/${id}/assign`, { assignedTo }),
  comment: (id: string, body: string, isInternal: boolean) =>
    send<Ticket>("POST", `${tickets}/${id}/comments`, { body, isInternal }),
  resolve: (id: string, resolution: string) =>
    send<Ticket>("POST", `${tickets}/${id}/resolve`, { resolution }),
  reopen: (id: string, reason: string) => send<Ticket>("POST", `${tickets}/${id}/reopen`, { reason }),
  closeTicket: (id: string) => send<Ticket>("POST", `${tickets}/${id}/close`, {}),
};
