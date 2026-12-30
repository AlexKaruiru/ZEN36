import { send } from "./client";
import type { components } from "./schema";

type Schemas = components["schemas"];

export type ImportResult = Schemas["ImportResult"];
export type ImportProblem = Schemas["ImportProblem"];

/** The most rows the backend takes in one go. */
export const maxImportRows = 2000;

/** Every list that can be brought in: where to, and what a row of it is. */
export interface ImportRows {
  "/v1/ledger/accounts/import": Schemas["CreateAccountRequest"];
  "/v1/ledger/ar/customers/import": Schemas["CreateCustomerRequest"];
  "/v1/ledger/ap/suppliers/import": Schemas["CreateSupplierRequest"];
  "/v1/inv/items/import": Schemas["CreateItemRequest"];
  "/v1/hr/employees/import": Schemas["CreateEmployeeRequest"];
  "/v1/edu/students/import": Schemas["AdmitStudentRequest"];
}

/** All rows are saved or none. checkOnly: says what is wrong and saves nothing. */
export const importRows = (route: keyof ImportRows, rows: object[], checkOnly: boolean) =>
  send<ImportResult>("POST", route, { checkOnly, rows });
