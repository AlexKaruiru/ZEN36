import { get, query, send } from "../client";
import type { components } from "../schema";

type Schemas = components["schemas"];

export type SchoolChoices = Schemas["SchoolChoicesDto"];
export type Term = Schemas["TermDto"];
export type Grade = Schemas["GradeDto"];
export type Stream = Schemas["StreamDto"];
export type Subject = Schemas["SubjectDto"];
export type Assignment = Schemas["AssignmentDto"];
export type Scale = Schemas["ScaleDto"];
export type Band = Schemas["GradeBandInput"];
export type Student = Schemas["StudentDto"];
export type NewStudent = Schemas["AdmitStudentRequest"];
export type StudentDetails = Schemas["UpdateStudentRequest"];
export type Register = Schemas["RegisterDto"];
export type Attendance = NonNullable<Schemas["RegisterLineDto"]["status"]>;
export type AttendanceSummary = Schemas["AttendanceSummaryDto"];
export type FeeStructure = Schemas["FeeStructureDto"];
export type FeeLine = Schemas["FeeLineInput"];
export type Bursary = Schemas["BursaryDto"];
export type BilledStudent = Schemas["BilledStudentDto"];
export type BillingRun = Schemas["BillingRunDto"];
export type Exam = Schemas["ExamDto"];
export type ExamDetail = Schemas["ExamDetailDto"];
export type ExamSheet = Schemas["ExamSheetDto"];
export type MarkSheet = Schemas["MarkSheetDto"];
export type Combination = Schemas["CombinationDto"];
export type ResultRow = Schemas["ResultRowDto"];
export type ResultSlip = Schemas["ResultSlipDto"];
export type Roster = Schemas["DutyRosterDto"];
export type RosterSummary = Schemas["DutyRosterSummaryDto"];
export type Teacher = Schemas["DutyTeacherInput"];
export type Away = Schemas["AwayInput"];
export type Dormitory = Schemas["DormitoryDto"];
export type Occupancy = Schemas["OccupancyDto"];
export type Boarder = Schemas["BoarderDto"];
export type Exeat = Schemas["ExeatDto"];
export type Timetable = Schemas["TimetableDto"];
export type TimetableSummary = Schemas["TimetableSummaryDto"];
export type Lesson = Schemas["LessonDto"];
export type Cover = Schemas["CoverDto"];

const root = "/v1/edu";
const at = (list: string, code: string) => `${root}/${list}/${encodeURIComponent(code)}`;

export const schoolApi = {
  choices: () => get<SchoolChoices>(`${root}/choices`),
  terms: () => get<Term[]>(`${root}/terms`),
  addTerm: (body: Schemas["CreateTermRequest"]) => send<Term>("POST", `${root}/terms`, body),
  changeTerm: (code: string, body: Schemas["ChangeTermRequest"]) =>
    send<Term>("PUT", at("terms", code), body),
  /** With their streams. */
  grades: () => get<Grade[]>(`${root}/grades`),
  addGrade: (body: Schemas["CreateGradeRequest"]) => send<Grade>("POST", `${root}/grades`, body),
  changeGrade: (code: string, body: Schemas["ChangeGradeRequest"]) =>
    send<Grade>("PUT", at("grades", code), body),
  addStream: (body: Schemas["CreateStreamRequest"]) => send<Stream>("POST", `${root}/streams`, body),
  changeStream: (code: string, body: Schemas["ChangeStreamRequest"]) =>
    send<Stream>("PUT", at("streams", code), body),
  subjects: () => get<Subject[]>(`${root}/subjects`),
  addSubject: (body: Schemas["CreateSubjectRequest"]) => send<Subject>("POST", `${root}/subjects`, body),
  changeSubject: (code: string, body: Schemas["ChangeSubjectRequest"]) =>
    send<Subject>("PUT", at("subjects", code), body),
  teachers: (year: number) => get<Assignment[]>(`${root}/teachers${query({ year })}`),
  assign: (body: Schemas["AssignTeacherRequest"]) => send<Assignment>("POST", `${root}/teachers`, body),
  scales: () => get<Scale[]>(`${root}/grading-scales`),
  addScale: (body: Schemas["CreateScaleRequest"]) => send<Scale>("POST", `${root}/grading-scales`, body),

  students: (year: number) => get<Student[]>(`${root}/students${query({ year })}`),
  student: (no: string) => get<Student>(at("students", no)),
  admit: (body: NewStudent) => send<Student>("POST", `${root}/students`, body),
  changeStudent: (no: string, body: StudentDetails) => send<Student>("PUT", at("students", no), body),
  move: (no: string, body: Schemas["MoveStudentRequest"]) =>
    send<Student>("POST", `${at("students", no)}/move`, body),
  leave: (no: string, body: Schemas["LeaveStudentRequest"]) =>
    send<Student>("POST", `${at("students", no)}/leave`, body),
  promote: (fromYear: number) =>
    send<Schemas["PromotionDto"]>("POST", `${root}/students/promote`, { fromYear }),

  register: (stream: string, date: string) => get<Register>(`${root}/attendance${query({ stream, date })}`),
  takeRegister: (body: Schemas["TakeRegisterRequest"]) => send<Register>("POST", `${root}/attendance`, body),
  attendance: (term: string, filter: { stream?: string; student?: string }) =>
    get<AttendanceSummary[]>(`${root}/attendance/summary${query({ term, ...filter })}`),

  fees: (term: string) => get<FeeStructure[]>(`${root}/fees/structures/list${query({ term })}`),
  /** The same lines for every grade from one to the other. */
  setFees: (body: Schemas["SetFeeSlabRequest"]) =>
    send<FeeStructure[]>("PUT", `${root}/fees/structures/slab`, body),
  copyFees: (body: Schemas["CopyFeeStructuresRequest"]) =>
    send<FeeStructure[]>("POST", `${root}/fees/structures/copy`, body),
  bill: (termCode: string, gradeCode: string | null) =>
    send<BillingRun>("POST", `${root}/fees/bill`, { termCode, gradeCode }),
  billed: (term: string) => get<BilledStudent[]>(`${root}/fees/billed${query({ term })}`),
  options: (term: string, student: string) =>
    get<Schemas["FeeOptionsDto"]>(`${root}/fees/options${query({ term, student })}`),
  setOptions: (body: Schemas["SetFeeOptionsRequest"]) =>
    send<Schemas["FeeOptionsDto"]>("PUT", `${root}/fees/options`, body),
  bursaries: (term: string) => get<Bursary[]>(`${root}/fees/bursaries${query({ term })}`),
  addBursary: (body: Schemas["AddBursaryRequest"]) => send<Bursary>("POST", `${root}/fees/bursaries`, body),
  removeBursary: (b: Bursary) =>
    send<void>(
      "DELETE",
      `${at("fees/bursaries", b.termCode)}/${encodeURIComponent(b.admissionNo)}/${encodeURIComponent(b.name)}`,
      undefined,
    ),
  statement: (student: string) => get<Schemas["FeeStatementDto"]>(at("fees/statement", student)),

  exams: (year: number) => get<Exam[]>(`${root}/exams${query({ year })}`),
  exam: (code: string) => get<ExamDetail>(at("exams", code)),
  addExam: (body: Schemas["CreateExamRequest"]) => send<Exam>("POST", `${root}/exams`, body),
  changeExam: (code: string, body: Schemas["ChangeExamRequest"]) =>
    send<Exam>("PUT", at("exams", code), body),
  removeExam: (code: string) => send<void>("DELETE", at("exams", code), undefined),
  markSheet: (code: string, stream: string, subject: string) =>
    get<MarkSheet>(`${at("exams", code)}/marks${query({ stream, subject })}`),
  enterMarks: (code: string, body: Schemas["EnterMarksRequest"]) =>
    send<Schemas["MarksSavedDto"]>("POST", `${at("exams", code)}/marks`, body),
  publishExam: (code: string) => send<Exam>("POST", `${at("exams", code)}/publish`, undefined),
  reopenExam: (code: string) => send<Exam>("POST", `${at("exams", code)}/reopen`, undefined),
  combinations: (year: number) => get<Combination[]>(`${root}/combinations${query({ year })}`),
  addCombination: (body: Schemas["CreateCombinationRequest"]) =>
    send<Combination>("POST", `${root}/combinations`, body),
  removeCombination: (code: string) => send<void>("DELETE", at("combinations", code), undefined),
  results: (source: string, grade: string) => get<ResultRow[]>(`${root}/results${query({ source, grade })}`),
  slip: (source: string, admissionNo: string) =>
    get<ResultSlip>(`${root}/results/slip${query({ source, admissionNo })}`),

  rosters: () => get<RosterSummary[]>(`${root}/duty-rosters`),
  roster: (code: string) => get<Roster>(at("duty-rosters", code)),
  addRoster: (body: Schemas["CreateDutyRosterRequest"]) => send<Roster>("POST", `${root}/duty-rosters`, body),
  replanRoster: (code: string, body: Schemas["RegenerateRosterRequest"]) =>
    send<Roster>("POST", `${at("duty-rosters", code)}/regenerate`, body),
  swapDuty: (code: string, body: Schemas["SwapDutyRequest"]) =>
    send<Roster>("POST", `${at("duty-rosters", code)}/swap`, body),
  removeRoster: (code: string) => send<void>("DELETE", at("duty-rosters", code), undefined),
  onDuty: (date: string) => get<Schemas["OnDutyDto"][]>(`${root}/duty-rosters/on-duty${query({ date })}`),

  dormitories: () => get<Dormitory[]>(`${root}/boarding/dormitories`),
  addDormitory: (body: Schemas["CreateDormitoryRequest"]) =>
    send<Dormitory>("POST", `${root}/boarding/dormitories`, body),
  changeDormitory: (code: string, body: Schemas["ChangeDormitoryRequest"]) =>
    send<Dormitory>("PUT", at("boarding/dormitories", code), body),
  occupancy: (term: string) => get<Occupancy[]>(`${root}/boarding/occupancy${query({ term })}`),
  boarders: (term: string) => get<Boarder[]>(`${root}/boarding/boarders${query({ term })}`),
  giveBed: (body: Schemas["AllocateBedRequest"]) =>
    send<Boarder>("POST", `${root}/boarding/allocations`, body),
  removeBed: (term: string, student: string) =>
    send<boolean>("DELETE", `${at("boarding/allocations", term)}/${encodeURIComponent(student)}`, undefined),
  rollOver: (fromTermCode: string, toTermCode: string) =>
    send<Schemas["RollOverDto"]>("POST", `${root}/boarding/roll-over`, { fromTermCode, toTermCode }),
  outNow: () => get<Exeat[]>(`${root}/boarding/exeats`),
  sendOut: (body: Schemas["CreateExeatRequest"]) => send<Exeat>("POST", `${root}/boarding/exeats`, body),
  back: (id: string) => send<Exeat>("POST", `${root}/boarding/exeats/${id}/return`, undefined),

  timetables: () => get<TimetableSummary[]>(`${root}/timetables`),
  timetable: (code: string) => get<Timetable>(at("timetables", code)),
  addTimetable: (body: Schemas["CreateTimetableRequest"]) =>
    send<Timetable>("POST", `${root}/timetables`, body),
  arrange: (code: string, body: Schemas["GenerateTimetableRequest"]) =>
    send<Timetable>("POST", `${at("timetables", code)}/generate`, body),
  addLesson: (code: string, body: Schemas["AddLessonRequest"]) =>
    send<Timetable>("POST", `${at("timetables", code)}/lessons`, body),
  removeLesson: (code: string, l: Pick<Lesson, "streamCode" | "day" | "period">) =>
    send<Timetable>(
      "DELETE",
      `${at("timetables", code)}/lessons/${encodeURIComponent(l.streamCode)}/${l.day}/${l.period}`,
      undefined,
    ),
  moveLesson: (code: string, body: Schemas["MoveLessonRequest"]) =>
    send<Timetable>("POST", `${at("timetables", code)}/move`, body),
  publishTimetable: (code: string) => send<Timetable>("POST", `${at("timetables", code)}/publish`, undefined),
  removeTimetable: (code: string) => send<void>("DELETE", at("timetables", code), undefined),
  cover: (code: string, date: string) => get<Cover[]>(`${at("timetables", code)}/cover${query({ date })}`),
  planCover: (code: string, body: Schemas["CoverRequest"]) =>
    send<Cover[]>("POST", `${at("timetables", code)}/cover`, body),
};
