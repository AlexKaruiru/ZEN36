import { download, get, getText, query, send } from "../client";
import type { components } from "../schema";

type Schemas = components["schemas"];

export type Report = Schemas["ReportDefinition"];
export type ReportParameter = Schemas["ReportParameter"];
export type ReportColumn = Schemas["ReportColumn"];
export type ReportResult = Schemas["ReportResultDto"];
export type ReportRun = Schemas["ReportRunDto"];
export type ReportFormat = Schemas["ExportReportRequest"]["format"];
export type Schedule = Schemas["ReportScheduleDto"];
export type ScheduleChange = Schemas["UpdateReportScheduleRequest"];
/** By parameter name, as text: "2026-12-01", "@today", "12". */
export type Values = Record<string, string | null>;

const root = "/v1/rpt";

export const reportsApi = {
  /** Those the user may run. */
  list: () => get<Report[]>(`${root}/reports`),
  run: (code: string, parameters: Values) =>
    send<ReportResult>("POST", `${root}/reports/${code}/run`, { parameters }),
  /** Makes the file and keeps it as a run. */
  export: (code: string, format: ReportFormat, parameters: Values) =>
    send<ReportRun>("POST", `${root}/reports/${code}/export`, { format, parameters }),
  /** The newest: the user's own, or everyone's for who may see them. */
  runs: (take: number) => get<ReportRun[]>(`${root}/runs${query({ take })}`),
  download: (run: ReportRun) => download(`${root}/runs/${run.id}/file`, run.fileName ?? run.reportCode),

  text: (run: ReportRun) => getText(`${root}/runs/${run.id}/file`),

  schedules: () => get<Schedule[]>(`${root}/schedules`),
  addSchedule: (reportCode: string, format: ReportFormat, change: ScheduleChange) =>
    send<Schedule>("POST", `${root}/schedules`, { reportCode, format, ...change }),
  changeSchedule: (id: string, change: ScheduleChange) =>
    send<Schedule>("PUT", `${root}/schedules/${id}`, change),
  setScheduleActive: (id: string, isActive: boolean) =>
    send<Schedule>("POST", `${root}/schedules/${id}/active`, { isActive }),
};
