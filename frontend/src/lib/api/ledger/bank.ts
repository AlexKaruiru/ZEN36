import { get, query, send } from "../client";
import type { components } from "../schema";
import type { Seen } from "../types";

type Schemas = components["schemas"];

export type BankAccount = Schemas["BankAccountDto"];
export type BankEntry = Schemas["BankEntryDto"];
export type BankEntryKind = Schemas["BankEntryKind"];
export type StatementLine = Schemas["StatementLineDto"];
export type NewStatementLine = Omit<StatementLine, "id" | "matchedJournalLineId">;
export type BookLine = Schemas["BookLineDto"];
export type Reconciliation = Schemas["ReconciliationDto"];

const bank = "/v1/ledger/bank";
const account = (code: string) => `${bank}/accounts/${encodeURIComponent(code)}`;

export const bankApi = {
  accounts: () => get<BankAccount[]>(`${bank}/accounts`),
  createAccount: (request: Schemas["CreateBankAccountRequest"]) =>
    send<BankAccount>("POST", `${bank}/accounts`, request),
  updateAccount: (code: string, request: Schemas["UpdateBankAccountRequest"]) =>
    send<BankAccount>("PUT", account(code), request),
  setAccountActive: (code: string, active: boolean) =>
    send<BankAccount>("POST", `${account(code)}/${active ? "activate" : "deactivate"}`, {}),

  /** The newest 1000; for one account also the transfers into it. */
  entries: (bankAccount?: string) => get<BankEntry[]>(`${bank}/entries${query({ bankAccount })}`),
  entry: (id: string) => get<BankEntry>(`${bank}/entries/${id}`),
  createEntry: (request: Schemas["CreateBankEntryRequest"]) =>
    send<BankEntry>("POST", `${bank}/entries`, request),
  /** While it waits for approval. */
  correctEntry: (id: string, request: Schemas["CreateBankEntryRequest"]) =>
    send<BankEntry>("PUT", `${bank}/entries/${id}`, request),
  decideEntry: ({ id, changedAt }: Seen, decision: "approve" | "reject", remarks: string | null) =>
    send<BankEntry>("POST", `${bank}/entries/${id}/${decision}`, { remarks, changedAt }),

  reconciliation: (code: string, asOf: string) =>
    get<Reconciliation>(`${account(code)}/reconciliation${query({ asOf })}`),
  statement: (code: string) => get<StatementLine[]>(`${account(code)}/statement-lines`),
  importStatement: (code: string, lines: NewStatementLine[]) =>
    send<StatementLine[]>("POST", `${account(code)}/statement-lines`, { lines }),
  autoMatch: (code: string) => send<Schemas["AutoMatchDto"]>("POST", `${account(code)}/auto-match`, {}),
  match: (lineId: string, journalLineId: string) =>
    send<StatementLine>("POST", `${bank}/statement-lines/${lineId}/match`, { journalLineId }),
  unmatch: (lineId: string) => send<StatementLine>("POST", `${bank}/statement-lines/${lineId}/unmatch`, {}),
  removeStatementLine: (lineId: string) => send<void>("DELETE", `${bank}/statement-lines/${lineId}`, {}),
};
