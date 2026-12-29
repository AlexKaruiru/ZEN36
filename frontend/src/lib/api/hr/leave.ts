import { get, query, send } from "../client";
import type { components } from "../schema";

type Schemas = components["schemas"];

export type WorkWeek = Schemas["WorkWeekDto"];
export type LeaveType = Schemas["LeaveTypeDto"];
export type LeaveRequest = Schemas["LeaveRequestDto"];
export type LeaveBalance = Schemas["LeaveBalanceDto"];
export type LeaveYear = Schemas["LeaveYearDto"];
export type EmployeeLeave = Schemas["EmployeeLeaveDto"];
export type AskLeave = Schemas["AskLeaveRequest"];

const root = "/v1/hr/leave";
const one = (id: string) => `${root}/requests/${id}`;

export const leaveApi = {
  workWeek: () => get<WorkWeek>("/v1/hr/work-week"),
  setWorkWeek: (week: WorkWeek) => send<WorkWeek>("PUT", "/v1/hr/work-week", week),

  types: () => get<LeaveType[]>(`${root}/types`),
  createType: (request: Schemas["CreateLeaveTypeRequest"]) =>
    send<LeaveType>("POST", `${root}/types`, request),
  updateType: (code: string, request: Schemas["UpdateLeaveTypeRequest"]) =>
    send<LeaveType>("PUT", `${root}/types/${encodeURIComponent(code)}`, request),

  /** How many days it would take. */
  days: (typeCode: string, from: string, to: string, portion: number) =>
    get<Schemas["LeaveDaysDto"]>(`${root}/days${query({ typeCode, from, to, portion: String(portion) })}`),
  mine: (year: number) => get<LeaveYear>(`${root}/mine${query({ year: String(year) })}`),
  ask: (request: AskLeave) => send<LeaveRequest>("POST", `${root}/mine`, request),

  /** Leave on any day of the period, latest first. */
  requests: (from: string, to: string) => get<LeaveRequest[]>(`${root}/requests${query({ from, to })}`),
  request: (id: string) => get<LeaveRequest>(one(id)),
  /** By HR, for somebody. */
  enter: (request: Schemas["EnterLeaveRequest"]) => send<LeaveRequest>("POST", `${root}/requests`, request),
  decide: (id: string, decision: "approve" | "reject", remarks: string | null) =>
    send<LeaveRequest>("POST", `${one(id)}/${decision}`, { remarks }),
  cancel: (id: string, reason: string | null) => send<LeaveRequest>("POST", `${one(id)}/cancel`, { reason }),

  balances: (year: number) => get<EmployeeLeave[]>(`${root}/balances${query({ year: String(year) })}`),
  of: (code: string, year: number) =>
    get<LeaveYear>(`${root}/balances/${encodeURIComponent(code)}${query({ year: String(year) })}`),
  adjust: (request: Schemas["AdjustLeaveRequest"]) => send<LeaveYear>("POST", `${root}/adjustments`, request),
  carryOver: (year: number) => send<Schemas["CarryOverResultDto"]>("POST", `${root}/carry-over/${year}`, {}),
};
