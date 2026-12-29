import { get, query, send } from "../client";
import type { components } from "../schema";
import type { Seen } from "../types";

type Schemas = components["schemas"];

export type SalesQuote = Schemas["SalesQuoteDto"];
export type QuoteOutcome = Schemas["QuoteOutcome"];
export type PriceList = Schemas["PriceListDto"];
export type PriceListPrices = Schemas["PriceListPricesDto"];
export type ListPrice = Schemas["ListPriceDto"];
export type NewPrice = Schemas["PriceRequest"];
export type CustomerTerms = Schemas["CustomerTermsDto"];
export type SalePrices = Schemas["SalePricesDto"];

const quotes = "/v1/sales/quotes";
const lists = "/v1/sales/price-lists";
const listOf = (code: string) => `${lists}/${encodeURIComponent(code)}`;

export const quotesApi = {
  /** The newest 500. */
  list: (outcome?: QuoteOutcome) => get<SalesQuote[]>(`${quotes}${query({ outcome })}`),
  one: (id: string) => get<SalesQuote>(`${quotes}/${id}`),
  create: (request: Schemas["CreateSalesQuoteRequest"]) => send<SalesQuote>("POST", quotes, request),
  /** While it waits for approval. */
  correct: (id: string, request: Schemas["CreateSalesQuoteRequest"]) =>
    send<SalesQuote>("PUT", `${quotes}/${id}`, request),
  decide: ({ id, changedAt }: Seen, decision: "approve" | "reject", remarks: string | null) =>
    send<SalesQuote>("POST", `${quotes}/${id}/${decision}`, { remarks, changedAt }),
  decline: (id: string, reason: string) => send<SalesQuote>("POST", `${quotes}/${id}/decline`, { reason }),
  extend: (id: string, validUntil: string) =>
    send<SalesQuote>("POST", `${quotes}/${id}/extend`, { validUntil }),
};

export const pricesApi = {
  /** What to propose, for a customer or (without one) for anybody in a currency. */
  propose: (filter: { customerCode?: string; currencyCode?: string; date: string }) =>
    get<SalePrices>(`/v1/sales/prices${query(filter)}`),
  lists: () => get<PriceList[]>(lists),
  list: (code: string) => get<PriceListPrices>(listOf(code)),
  create: (request: Schemas["CreatePriceListRequest"]) => send<PriceListPrices>("POST", lists, request),
  update: (code: string, request: Schemas["UpdatePriceListRequest"]) =>
    send<PriceListPrices>("PUT", listOf(code), request),
  /** All of them or none; the same item, quantity and day again corrects the price. */
  setPrices: (code: string, prices: NewPrice[]) =>
    send<PriceListPrices>("POST", `${listOf(code)}/prices`, { prices }),
  removePrice: (code: string, id: string) =>
    send<PriceListPrices>("DELETE", `${listOf(code)}/prices/${id}`, null),
  terms: () => get<CustomerTerms[]>("/v1/sales/customer-terms"),
  setTerms: (customerCode: string, request: Schemas["SetCustomerTermsRequest"]) =>
    send<CustomerTerms>("PUT", `/v1/sales/customer-terms/${encodeURIComponent(customerCode)}`, request),
};
