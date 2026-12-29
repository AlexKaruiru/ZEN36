import { get, query, send } from "../client";
import type { components } from "../schema";

type Schemas = components["schemas"];

export type Choice = Schemas["ProjectChoiceDto"];
export type ProjectSummary = Schemas["ProjectSummaryDto"];
export type Project = Schemas["ProjectDto"];
export type ProjectTask = Schemas["ProjectTaskDto"];
export type ProjectMember = Schemas["ProjectMemberDto"];
export type Milestone = Schemas["MilestoneDto"];
export type TimeEntry = Schemas["TimeEntryDto"];
export type ProjectCost = Schemas["ProjectCostDto"];
export type ProjectInvoice = Schemas["ProjectInvoiceDto"];
export type ProjectBilling = Schemas["ProjectBillingDto"];
export type BillingMethod = Project["billing"];
export type ProjectStatus = Project["status"];
export type CostType = ProjectCost["type"];

const root = "/v1/prj";
const project = (code: string) => `${root}/projects/${encodeURIComponent(code)}`;

export const projectsApi = {
  /** Customers, income accounts, tax codes, people and branches for the forms. */
  choices: () => get<Schemas["ProjectChoicesDto"]>(`${root}/choices`),

  projects: () => get<ProjectSummary[]>(`${root}/projects`),
  project: (code: string) => get<Project>(project(code)),
  create: (request: Schemas["CreateProjectRequest"]) => send<Project>("POST", `${root}/projects`, request),
  update: (code: string, request: Schemas["UpdateProjectRequest"]) =>
    send<Project>("PUT", project(code), request),
  setStatus: (code: string, status: ProjectStatus) =>
    send<Project>("POST", `${project(code)}/status${query({ status })}`, {}),
  addTask: (code: string, request: Schemas["TaskRequest"]) =>
    send<Project>("POST", `${project(code)}/tasks`, request),
  updateTask: (code: string, task: string, request: Schemas["UpdateTaskRequest"]) =>
    send<Project>("PUT", `${project(code)}/tasks/${encodeURIComponent(task)}`, request),
  /** Adds someone to the team, or changes their role and rates. */
  setMember: (code: string, request: Schemas["MemberRequest"]) =>
    send<Project>("PUT", `${project(code)}/members`, request),
  addMilestone: (code: string, request: Schemas["MilestoneRequest"]) =>
    send<Project>("POST", `${project(code)}/milestones`, request),
  updateMilestone: (code: string, id: string, request: Schemas["MilestoneRequest"]) =>
    send<Project>("PUT", `${project(code)}/milestones/${id}`, request),
  reachMilestone: (code: string, id: string) =>
    send<Project>("POST", `${project(code)}/milestones/${id}/reach`, {}),

  costs: (code: string) => get<ProjectCost[]>(`${project(code)}/costs`),
  addCost: (code: string, request: Schemas["CostRequest"]) =>
    send<ProjectCost>("POST", `${project(code)}/costs`, request),
  removeCost: (code: string, id: string) => send<void>("DELETE", `${project(code)}/costs/${id}`, {}),
  invoices: (code: string) => get<ProjectInvoice[]>(`${project(code)}/invoices`),

  /** The projects the user may log time on now. */
  timeProjects: () => get<Schemas["TimeProjectDto"][]>(`${root}/time/projects`),
  time: (filter: {
    from: string;
    to: string;
    project?: string;
    person?: string;
    status?: TimeEntry["status"];
  }) => get<TimeEntry[]>(`${root}/time${query(filter)}`),
  logTime: (request: Schemas["LogTimeRequest"]) => send<TimeEntry>("POST", `${root}/time`, request),
  submitTime: (id: string) => send<TimeEntry>("POST", `${root}/time/${id}/submit`, {}),
  approveTime: (id: string) => send<TimeEntry>("POST", `${root}/time/${id}/approve`, {}),
  rejectTime: (id: string, reason: string) =>
    send<TimeEntry>("POST", `${root}/time/${id}/reject`, { reason }),
  removeTime: (id: string) => send<void>("DELETE", `${root}/time/${id}`, {}),

  billingList: () => get<Schemas["BillingSummaryDto"][]>(`${root}/billing`),
  /** What an invoice up to that day would say, and what was invoiced before. */
  billing: (code: string, upTo: string) =>
    get<ProjectBilling>(`${root}/billing/${encodeURIComponent(code)}${query({ upTo })}`),
  bill: (code: string, upTo: string) => send<ProjectInvoice>("POST", `${project(code)}/bill`, { upTo }),
  billMilestone: (code: string, id: string) =>
    send<ProjectInvoice>("POST", `${project(code)}/milestones/${id}/invoice`, {}),
  /** After finance rejected it: what it billed can be billed again. */
  freeInvoice: (code: string, sequence: number) =>
    send<ProjectInvoice>("POST", `${project(code)}/invoices/${sequence}/free`, {}),
};
