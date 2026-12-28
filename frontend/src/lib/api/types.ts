// Types come from the contract: `pnpm gen:api` writes schema.d.ts from ../contracts/openapi.yaml.
// Never hand-write a type the contract defines; change the contract and regenerate.
import type { components } from "./schema";

type Schemas = components["schemas"];

export type ProblemDetails = Schemas["ProblemDetails"];
export type ModuleEntitlement = Schemas["ModuleEntitlementDto"];
export type Me = Schemas["MeDto"];
export type Account = Schemas["AccountDto"];
export type AccountType = Schemas["AccountType"];
export type JournalEntry = Schemas["JournalEntryDto"];
export type JournalSummary = Schemas["JournalSummaryDto"];
export type ReverseJournalRequest = Schemas["ReverseJournalRequest"];
export type FiscalPeriod = Schemas["FiscalPeriodDto"];
export type CreateFiscalPeriodRequest = Schemas["CreateFiscalPeriodRequest"];
export type ApprovalStatus = Schemas["ApprovalStatus"];
export type TaxCode = Schemas["TaxCodeDto"];
export type Currency = Schemas["CurrencyDto"];
export type PostJournalRequest = Schemas["PostJournalRequest"];

/** The version somebody looked at: a decision on an older one is refused. */
export type Seen = { id: string; changedAt: string };
