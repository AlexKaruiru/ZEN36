import { get, query, send } from "../client";
import type { components } from "../schema";
import type { Currency, TaxCode } from "../types";

type Schemas = components["schemas"];

export type StatementRow = Schemas["StatementRowDto"];
export type YearEndClose = Schemas["YearEndCloseDto"];
export type Budget = Schemas["BudgetDto"];
export type BudgetLineRequest = Schemas["BudgetLineRequest"];
export type BudgetVsActualRow = Schemas["BudgetVsActualRowDto"];
export type ExchangeRate = Schemas["ExchangeRateDto"];
export type PostingRule = Schemas["PostingRuleDto"];
export type PostingRuleLine = Schemas["PostingRuleLineRequest"];

interface Range {
  from: string;
  to: string;
}

const ledger = "/v1/ledger";
const decide =
  <T>(list: string) =>
  (key: string, decision: "approve" | "reject" | "return", remarks: string | null) =>
    send<T>("POST", `${ledger}/${list}/${encodeURIComponent(key)}/${decision}`, { remarks });

export const reportsApi = {
  /** from "" = balances: everything up to that day. */
  trialBalance: (range: Range) =>
    get<Schemas["TrialBalanceDto"]>(`${ledger}/reports/trial-balance${query({ ...range })}`),
  profitAndLoss: (range: Range) =>
    get<Schemas["ProfitAndLossDto"]>(`${ledger}/reports/profit-and-loss${query({ ...range })}`),
  balanceSheet: (asOf: string) =>
    get<Schemas["BalanceSheetDto"]>(`${ledger}/reports/balance-sheet${query({ asOf })}`),
  previewYearEnd: (yearEnd: string) =>
    get<YearEndClose>(`${ledger}/year-end-close/preview${query({ yearEnd })}`),
  closeYear: (yearEnd: string) => send<YearEndClose>("POST", `${ledger}/year-end-close`, { yearEnd }),
};

export const budgetApi = {
  list: () => get<Budget[]>(`${ledger}/budgets`),
  one: (code: string) => get<Budget>(`${ledger}/budgets/${encodeURIComponent(code)}`),
  create: (request: Schemas["CreateBudgetRequest"]) => send<Budget>("POST", `${ledger}/budgets`, request),
  update: (code: string, request: Schemas["UpdateBudgetRequest"]) =>
    send<Budget>("PUT", `${ledger}/budgets/${encodeURIComponent(code)}`, request),
  decide: decide<Budget>("budgets"),
  vsActual: (code: string, range: Range) =>
    get<Schemas["BudgetVsActualDto"]>(
      `${ledger}/budgets/${encodeURIComponent(code)}/vs-actual${query({ ...range })}`,
    ),
};

const active = (on: boolean) => (on ? "activate" : "deactivate");

export const setupApi = {
  createTaxCode: (request: Schemas["CreateTaxCodeRequest"]) =>
    send<TaxCode>("POST", `${ledger}/tax-codes`, request),
  renameTaxCode: (code: string, name: string) =>
    send<TaxCode>("PUT", `${ledger}/tax-codes/${encodeURIComponent(code)}`, { name }),
  setTaxCodeActive: (code: string, on: boolean) =>
    send<TaxCode>("POST", `${ledger}/tax-codes/${encodeURIComponent(code)}/${active(on)}`, {}),
  decideTaxCode: decide<TaxCode>("tax-codes"),

  createCurrency: (request: Schemas["CreateCurrencyRequest"]) =>
    send<Currency>("POST", `${ledger}/currencies`, request),
  setCurrencyActive: (code: string, on: boolean) =>
    send<Currency>("POST", `${ledger}/currencies/${code}/${active(on)}`, {}),
  /** The newest 1000. */
  rates: (currency: string) => get<ExchangeRate[]>(`${ledger}/exchange-rates${query({ currency })}`),
  createRate: (request: Schemas["CreateExchangeRateRequest"]) =>
    send<ExchangeRate>("POST", `${ledger}/exchange-rates`, request),
  correctRate: (id: string, rate: number) =>
    send<ExchangeRate>("PUT", `${ledger}/exchange-rates/${id}`, { rate }),
  decideRate: decide<ExchangeRate>("exchange-rates"),

  rules: () => get<PostingRule[]>(`${ledger}/posting-rules`),
  rule: (code: string) => get<PostingRule>(`${ledger}/posting-rules/${encodeURIComponent(code)}`),
  createRule: (request: Schemas["CreatePostingRuleRequest"]) =>
    send<PostingRule>("POST", `${ledger}/posting-rules`, request),
  updateRule: (code: string, request: Schemas["UpdatePostingRuleRequest"]) =>
    send<PostingRule>("PUT", `${ledger}/posting-rules/${encodeURIComponent(code)}`, request),
  decideRule: decide<PostingRule>("posting-rules"),
};
