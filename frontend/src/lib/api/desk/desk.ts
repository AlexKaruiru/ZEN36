import { download, get, getFile, query, send, upload } from "../client";
import type { components } from "../schema";

type Schemas = components["schemas"];

export type StaffTicket = Schemas["StaffTicketDto"];
export type StaffTicketRow = Schemas["StaffTicketSummaryDto"];
export type TicketEvent = Schemas["StaffTicketEventDto"];
export type TicketFile = Schemas["StaffTicketFileDto"];
export type Severity = Schemas["StaffTicketSeverity"];
export type SeverityLevel = Schemas["SeverityLevelDto"];
export type DeskCategory = Schemas["DeskCategoryDto"];
export type WorkingHours = Schemas["WorkingHoursDto"];
export type TicketMove = Schemas["StaffTicketMoveDto"];
export type TicketStage = Schemas["TicketStageDto"];
export type StageKind = Schemas["TicketStageKind"];
export type Performance = Schemas["StaffPerformanceDto"];

const root = "/v1/desk";
const tickets = `${root}/tickets`;
const one = (id: string) => `${tickets}/${id}`;

export const deskApi = {
  choices: () => get<Schemas["DeskChoicesDto"]>(`${root}/choices`),

  tickets: (withClosed: boolean) => get<StaffTicketRow[]>(`${tickets}${query({ withClosed })}`),
  ticket: (id: string) => get<StaffTicket>(one(id)),
  save: (id: string | undefined, request: Schemas["StaffTicketRequest"]) =>
    id ? send<StaffTicket>("PUT", one(id), request) : send<StaffTicket>("POST", tickets, request),
  remove: (id: string) => send<void>("DELETE", one(id), {}),
  assign: (id: string, request: Schemas["AssignStaffTicketRequest"]) =>
    send<StaffTicket>("POST", `${one(id)}/assign`, request),
  move: (id: string, request: Schemas["MoveStaffTicketRequest"]) =>
    send<StaffTicket>("POST", `${one(id)}/move`, request),
  comment: (id: string, text: string) =>
    send<Schemas["StaffTicketCommentDto"]>("POST", `${one(id)}/comments`, { text }),

  addFile: (id: string, file: File, commentId?: string) =>
    upload<TicketFile>(`${one(id)}/files`, { file, commentId }),
  file: (id: string, fileId: string) => getFile(`${one(id)}/files/${fileId}`),
  downloadFile: (id: string, file: TicketFile) => download(`${one(id)}/files/${file.id}`, file.fileName),
  removeFile: (id: string, fileId: string) => send<void>("DELETE", `${one(id)}/files/${fileId}`, {}),

  categories: () => get<DeskCategory[]>(`${root}/categories`),
  saveCategory: (id: string | undefined, request: Schemas["DeskCategoryRequest"]) =>
    id
      ? send<DeskCategory>("PUT", `${root}/categories/${id}`, request)
      : send<DeskCategory>("POST", `${root}/categories`, request),
  stages: () => get<TicketStage[]>(`${root}/stages`),
  setStages: (request: Schemas["TicketStageRequest"][]) =>
    send<TicketStage[]>("PUT", `${root}/stages`, request),
  setSeverity: (severity: Severity, request: Schemas["SeverityLevelRequest"]) =>
    send<SeverityLevel>("PUT", `${root}/severities/${severity}`, request),
  workingHours: () => get<WorkingHours>(`${root}/working-hours`),
  setWorkingHours: (request: Schemas["WorkingHoursRequest"]) =>
    send<WorkingHours>("PUT", `${root}/working-hours`, request),

  performance: (range: { from: string; to: string }) =>
    get<Performance[]>(`${root}/performance${query(range)}`),
};
