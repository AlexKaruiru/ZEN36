import { get, query, send } from "../client";
import type { components } from "../schema";

type Schemas = components["schemas"];

export type Employee = Schemas["EmployeeDto"];
export type PayItem = Schemas["PayItemDto"];
export type PayItemKind = Schemas["PayItemKind"];
export type PayMethod = Schemas["PayMethod"];
export type PayBasis = Schemas["PayBasis"];
export type PayItemRate = Schemas["PayItemRateDto"];
export type Payslip = Schemas["PayslipDto"];
export type EmployeePayslip = Schemas["EmployeePayslipDto"];
export type PayrollRun = Schemas["PayrollRunDto"];

const root = "/v1/hr";
const employee = (code: string) => `${root}/employees/${encodeURIComponent(code)}`;
const payItem = (code: string) => `${root}/pay-items/${encodeURIComponent(code)}`;

export const payrollApi = {
  accounts: () => get<Schemas["PayAccountDto"][]>(`${root}/accounts`),

  employees: () => get<Employee[]>(`${root}/employees`),
  employee: (code: string) => get<Employee>(employee(code)),
  createEmployee: (request: Schemas["CreateEmployeeRequest"]) =>
    send<Employee>("POST", `${root}/employees`, request),
  updateEmployee: (code: string, request: Schemas["UpdateEmployeeRequest"]) =>
    send<Employee>("PUT", employee(code), request),
  /** Replaces what the employee has; items for everyone are not in it. */
  setEmployeeItems: (code: string, items: Schemas["EmployeePayItemRequest"][]) =>
    send<Employee>("PUT", `${employee(code)}/pay-items`, { items }),
  payslipsOf: (code: string) => get<EmployeePayslip[]>(`${employee(code)}/payslips`),

  payItems: () => get<PayItem[]>(`${root}/pay-items`),
  createPayItem: (request: Schemas["CreatePayItemRequest"]) =>
    send<PayItem>("POST", `${root}/pay-items`, request),
  updatePayItem: (code: string, request: Schemas["UpdatePayItemRequest"]) =>
    send<PayItem>("PUT", payItem(code), request),
  addRate: (code: string, request: Schemas["AddPayItemRateRequest"]) =>
    send<PayItem>("POST", `${payItem(code)}/rates`, request),
  setPayItemActive: (code: string, isActive: boolean) =>
    send<PayItem>("POST", `${payItem(code)}/${isActive ? "activate" : "deactivate"}`, {}),

  /** Newest month first, without their payslips. */
  runs: () => get<PayrollRun[]>(`${root}/payroll-runs`),
  run: (id: string) => get<PayrollRun>(`${root}/payroll-runs/${id}`),
  preview: (period: string, payDate: string) =>
    get<PayrollRun>(`${root}/payroll-runs/preview${query({ period, payDate })}`),
  createRun: (period: string, payDate: string) =>
    send<PayrollRun>("POST", `${root}/payroll-runs`, { period, payDate }),
  decide: (id: string, decision: "approve" | "reject", remarks: string | null) =>
    send<PayrollRun>("POST", `${root}/payroll-runs/${id}/${decision}`, { remarks }),
  /** Once more to the ledger, after it refused. */
  post: (id: string) => send<PayrollRun>("POST", `${root}/payroll-runs/${id}/post`, {}),
};
