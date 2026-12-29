import { get, query, send } from "../client";
import type { components } from "../schema";

type Schemas = components["schemas"];

export type ClockMethod = Schemas["ClockMethod"];
export type ClockDirection = Schemas["ClockDirection"];
export type ClockDeviceKind = Schemas["ClockDeviceKind"];
export type DayStatus = Schemas["DayStatus"];
export type AttendanceMark = Schemas["AttendanceMark"];
export type AttendanceDay = Schemas["AttendanceDayDto"];
export type AttendanceRow = Schemas["AttendanceRowDto"];
export type AttendanceOne = Schemas["AttendanceOneDto"];
export type AttendanceMonthRow = Schemas["AttendanceMonthRowDto"];
export type ClockEvent = Schemas["ClockEventDto"];
export type MyAttendance = Schemas["MyAttendanceDto"];
export type WorkPlace = Schemas["WorkPlaceDto"];
export type ClockDevice = Schemas["ClockDeviceDto"];
export type StaffSignIn = Schemas["StaffSignInDto"];
export type Clocked = Schemas["ClockedDto"];

const root = "/v1/hr/attendance";
const clock = "/v1/hr/clock";
const enc = encodeURIComponent;

export const attendanceApi = {
  /** `period`: the first day of a month. */
  mine: (period: string) => get<MyAttendance>(`${root}/mine${query({ period })}`),
  clock: (request: Schemas["ClockRequest"]) => send<Clocked>("POST", `${root}/mine`, request),

  day: (day: string) => get<Schemas["AttendanceRegisterDto"]>(`${root}/days/${day}`),
  month: (period: string) => get<AttendanceMonthRow[]>(`${root}/months/${period}`),
  one: (code: string, day: string) => get<AttendanceOne>(`${root}/days/${day}/employees/${enc(code)}`),
  /** null: no mark any more, the clock counts. */
  mark: (code: string, day: string, mark: AttendanceMark | null, note: string | null) =>
    send<AttendanceOne>("PUT", `${root}/days/${day}/employees/${enc(code)}/mark`, { mark, note }),
  addEvent: (code: string, request: Schemas["AddClockEventRequest"]) =>
    send<AttendanceOne>("POST", `${root}/employees/${enc(code)}/events`, request),
  voidEvent: (id: string, reason: string) =>
    send<AttendanceOne>("POST", `${root}/events/${id}/void`, { reason }),

  choices: () => get<Schemas["ClockChoicesDto"]>(`${clock}/choices`),
  places: () => get<WorkPlace[]>(`${clock}/places`),
  savePlace: (isNew: boolean, request: Schemas["WorkPlaceRequest"]) =>
    isNew
      ? send<WorkPlace>("POST", `${clock}/places`, request)
      : send<WorkPlace>("PUT", `${clock}/places/${enc(request.code)}`, request),
  screen: (code: string) => get<Schemas["ClockScreenDto"]>(`${clock}/places/${enc(code)}/screen`),
  pin: (request: Schemas["PinClockRequest"]) => send<Clocked>("POST", `${clock}/pin`, request),
  devices: () => get<ClockDevice[]>(`${clock}/devices`),
  /** The answer has the key, this once. */
  addDevice: (request: Schemas["ClockDeviceRequest"]) =>
    send<Schemas["ClockDeviceKeyDto"]>("POST", `${clock}/devices`, request),
  updateDevice: (request: Schemas["ClockDeviceRequest"]) =>
    send<ClockDevice>("PUT", `${clock}/devices/${enc(request.code)}`, request),
  newKey: (code: string) =>
    send<Schemas["ClockDeviceKeyDto"]>("POST", `${clock}/devices/${enc(code)}/key`, {}),
  staff: () => get<StaffSignIn[]>(`${clock}/staff`),
  setStaff: (code: string, request: Schemas["StaffSignInRequest"]) =>
    send<StaffSignIn>("PUT", `${clock}/staff/${enc(code)}`, request),
};
