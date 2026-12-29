import { get, query, send } from "../client";
import type { components } from "../schema";
import type { Seen } from "../types";

/**
 * Receivables and payables are each other's mirror image in the backend: customers, invoices and receipts on one side,
 * suppliers, bills and payments on the other. Here both get the same names, so one set of screens (src/screens/trade)
 * serves both. The shapes that travel are still the contract's.
 */
type Schemas = components["schemas"];

/** A customer or a supplier. */
export type Party = Omit<Schemas["SupplierDto"], "payableAccountCode"> & {
  /** Its receivable or payable account in the ledger. */
  accountCode: string;
  /** Customers only; null = no limit. */
  creditLimit: number | null;
};
export type PartyDetails = Pick<Party, "name" | "paymentTermsDays" | "creditLimit" | "taxNumber" | "email">;
export type NewParty = PartyDetails & Pick<Party, "code" | "currencyCode" | "accountCode">;

/** An invoice to a customer or a bill from a supplier. */
export type TradeDocument = Omit<
  Schemas["BillDto"],
  "supplierCode" | "supplierInvoiceNumber" | "billDate" | "lines"
> & {
  partyCode: string;
  /** The supplier's own invoice number; null on invoices. */
  partyNumber: string | null;
  date: string;
  lines: DocumentLine[];
};
export type DocumentLine = Omit<Schemas["BillLineDto"], "expenseAccountCode"> & { accountCode: string };
export interface NewDocument {
  partyCode: string;
  partyNumber: string;
  date: string;
  reference: string | null;
  description: string;
  lines: Pick<DocumentLine, "description" | "accountCode" | "quantity" | "unitPrice" | "taxCode">[];
}

/** Money received from a customer or paid to a supplier. */
export type Settlement = Omit<Schemas["PaymentDto"], "supplierCode" | "paymentDate" | "allocations"> & {
  partyCode: string;
  date: string;
  allocations: { documentId: string; amount: number }[];
};
export type NewSettlement = Pick<
  Settlement,
  "partyCode" | "date" | "amount" | "bankAccountCode" | "reference" | "allocations"
>;

/** A credit note to a customer or a debit note to a supplier. */
export type TradeNote = Schemas["TradeNoteDto"];
export type NewNote = Schemas["SaveTradeNoteRequest"];
/** What is left over from a receipt, a payment or a note. */
export type OpenCredit = Schemas["OpenCreditDto"];
export type CreditUse = Schemas["CreditUseDto"];
export type Refund = Schemas["RefundDto"];

/** What one customer or supplier owes or is owed, by how late it is. */
export type AgingRow = Omit<Schemas["ApAgingRowDto"], "supplierCode" | "supplierName"> & {
  code: string;
  name: string;
};

interface Shapes<P, D, S, A> {
  base: string;
  /** As in the addresses: "customers", "invoices", "receipts"; and the filter's name, "customer". */
  parties: string;
  documents: string;
  settlements: string;
  notes: string;
  party: string;
  toParty: (dto: P) => Party;
  toDocument: (dto: D) => TradeDocument;
  toSettlement: (dto: S) => Settlement;
  toAging: (dto: A) => AgingRow;
  partyDetails: (details: PartyDetails) => unknown;
  newParty: (party: NewParty) => unknown;
  newDocument: (document: NewDocument) => unknown;
  newSettlement: (settlement: NewSettlement) => unknown;
}

function tradeApi<P, D, S, A>(s: Shapes<P, D, S, A>) {
  const parties = `/v1/ledger/${s.base}/${s.parties}`;
  const documents = `/v1/ledger/${s.base}/${s.documents}`;
  const settlements = `/v1/ledger/${s.base}/${s.settlements}`;
  const notes = `/v1/ledger/${s.base}/${s.notes}`;
  const credits = `/v1/ledger/${s.base}/credits`;
  const refunds = `/v1/ledger/${s.base}/refunds`;
  const one = (code: string) => `${parties}/${encodeURIComponent(code)}`;
  return {
    parties: async () => (await get<P[]>(parties)).map(s.toParty),
    createParty: async (party: NewParty) => s.toParty(await send<P>("POST", parties, s.newParty(party))),
    updateParty: async (code: string, details: PartyDetails) =>
      s.toParty(await send<P>("PUT", one(code), s.partyDetails(details))),
    setPartyActive: async (code: string, active: boolean) =>
      s.toParty(await send<P>("POST", `${one(code)}/${active ? "" : "de"}activate`, {})),

    documents: async ({ party, openOnly }: { party?: string; openOnly?: boolean }) =>
      (await get<D[]>(documents + query({ [s.party]: party, openOnly }))).map(s.toDocument),
    document: async (id: string) => s.toDocument(await get<D>(`${documents}/${id}`)),
    createDocument: async (document: NewDocument) =>
      s.toDocument(await send<D>("POST", documents, s.newDocument(document))),
    /** While it waits for approval, and only what was entered here (`sourceModule` is null). */
    correctDocument: async (id: string, document: NewDocument) =>
      s.toDocument(await send<D>("PUT", `${documents}/${id}`, s.newDocument(document))),
    decideDocument: async ({ id, changedAt }: Seen, decision: "approve" | "reject", remarks: string | null) =>
      s.toDocument(await send<D>("POST", `${documents}/${id}/${decision}`, { remarks, changedAt })),

    settlements: async (party?: string) =>
      (await get<S[]>(settlements + query({ [s.party]: party }))).map(s.toSettlement),
    settlement: async (id: string) => s.toSettlement(await get<S>(`${settlements}/${id}`)),
    createSettlement: async (settlement: NewSettlement) =>
      s.toSettlement(await send<S>("POST", settlements, s.newSettlement(settlement))),
    correctSettlement: async (id: string, settlement: NewSettlement) =>
      s.toSettlement(await send<S>("PUT", `${settlements}/${id}`, s.newSettlement(settlement))),
    decideSettlement: async (
      { id, changedAt }: Seen,
      decision: "approve" | "reject",
      remarks: string | null,
    ) => s.toSettlement(await send<S>("POST", `${settlements}/${id}/${decision}`, { remarks, changedAt })),

    notes: (party?: string) => get<TradeNote[]>(notes + query({ [s.party]: party })),
    note: (id: string) => get<TradeNote>(`${notes}/${id}`),
    /** `id`: of one that waits for approval, to correct it; null for a new one. */
    saveNote: (id: string | null, note: NewNote) =>
      id ? send<TradeNote>("PUT", `${notes}/${id}`, note) : send<TradeNote>("POST", notes, note),
    decideNote: ({ id, changedAt }: Seen, decision: "approve" | "reject", remarks: string | null) =>
      send<TradeNote>("POST", `${notes}/${id}/${decision}`, { remarks, changedAt }),

    credits: (party?: string) => get<OpenCredit[]>(credits + query({ [s.party]: party })),
    /** Of the record the credit came from, or of one it went to. */
    creditUses: (recordId: string) => get<CreditUse[]>(`${credits}/uses${query({ recordId })}`),
    spendCredit: (use: Schemas["UseCreditRequest"]) => send<OpenCredit>("POST", `${credits}/use`, use),

    refunds: (party?: string) => get<Refund[]>(refunds + query({ [s.party]: party })),
    refund: (id: string) => get<Refund>(`${refunds}/${id}`),
    saveRefund: (id: string | null, refund: Schemas["SaveRefundRequest"]) =>
      id ? send<Refund>("PUT", `${refunds}/${id}`, refund) : send<Refund>("POST", refunds, refund),
    decideRefund: ({ id, changedAt }: Seen, decision: "approve" | "reject", remarks: string | null) =>
      send<Refund>("POST", `${refunds}/${id}/${decision}`, { remarks, changedAt }),

    aging: async (asOf: string) =>
      (await get<A[]>(`/v1/ledger/${s.base}/aging${query({ asOf })}`)).map(s.toAging),
  };
}
export type TradeApi = ReturnType<typeof tradeApi>;

export const receivablesApi: TradeApi = tradeApi({
  base: "ar",
  parties: "customers",
  documents: "invoices",
  settlements: "receipts",
  notes: "credit-notes",
  party: "customer",
  toParty: ({ receivableAccountCode, ...dto }: Schemas["CustomerDto"]) => ({
    ...dto,
    accountCode: receivableAccountCode,
  }),
  toDocument: ({ customerCode, invoiceDate, lines, ...dto }: Schemas["InvoiceDto"]) => ({
    ...dto,
    partyCode: customerCode,
    partyNumber: null,
    date: invoiceDate,
    lines: lines.map(({ incomeAccountCode, ...l }) => ({ ...l, accountCode: incomeAccountCode })),
  }),
  toSettlement: ({ customerCode, receiptDate, allocations, ...dto }: Schemas["ReceiptDto"]) => ({
    ...dto,
    partyCode: customerCode,
    date: receiptDate,
    allocations: allocations.map((a) => ({ documentId: a.invoiceId, amount: a.amount })),
  }),
  toAging: ({ customerCode, customerName, ...row }: Schemas["AgingRowDto"]) => ({
    ...row,
    code: customerCode,
    name: customerName,
  }),
  partyDetails: (details): Schemas["UpdateCustomerRequest"] => details,
  newParty: ({ accountCode, ...party }): Schemas["CreateCustomerRequest"] => ({
    ...party,
    receivableAccountCode: accountCode,
  }),
  newDocument: (d): Schemas["CreateInvoiceRequest"] => ({
    customerCode: d.partyCode,
    invoiceDate: d.date,
    reference: d.reference,
    description: d.description,
    lines: d.lines.map(({ accountCode, ...l }) => ({ ...l, incomeAccountCode: accountCode })),
  }),
  newSettlement: ({ partyCode, date, allocations, ...rest }): Schemas["CreateReceiptRequest"] => ({
    ...rest,
    customerCode: partyCode,
    receiptDate: date,
    allocations: allocations.map((a) => ({ invoiceId: a.documentId, amount: a.amount })),
  }),
});

export const payablesApi: TradeApi = tradeApi({
  base: "ap",
  parties: "suppliers",
  documents: "bills",
  settlements: "payments",
  notes: "debit-notes",
  party: "supplier",
  toParty: ({ payableAccountCode, ...dto }: Schemas["SupplierDto"]) => ({
    ...dto,
    accountCode: payableAccountCode,
    creditLimit: null,
  }),
  toDocument: ({ supplierCode, supplierInvoiceNumber, billDate, lines, ...dto }: Schemas["BillDto"]) => ({
    ...dto,
    partyCode: supplierCode,
    partyNumber: supplierInvoiceNumber,
    date: billDate,
    lines: lines.map(({ expenseAccountCode, ...l }) => ({ ...l, accountCode: expenseAccountCode })),
  }),
  toSettlement: ({ supplierCode, paymentDate, allocations, ...dto }: Schemas["PaymentDto"]) => ({
    ...dto,
    partyCode: supplierCode,
    date: paymentDate,
    allocations: allocations.map((a) => ({ documentId: a.billId, amount: a.amount })),
  }),
  toAging: ({ supplierCode, supplierName, ...row }: Schemas["ApAgingRowDto"]) => ({
    ...row,
    code: supplierCode,
    name: supplierName,
  }),
  partyDetails: ({ creditLimit: _, ...details }): Schemas["UpdateSupplierRequest"] => details,
  newParty: ({ accountCode, creditLimit: _, ...party }): Schemas["CreateSupplierRequest"] => ({
    ...party,
    payableAccountCode: accountCode,
  }),
  newDocument: (d): Schemas["CreateBillRequest"] => ({
    supplierCode: d.partyCode,
    supplierInvoiceNumber: d.partyNumber,
    billDate: d.date,
    reference: d.reference,
    description: d.description,
    lines: d.lines.map(({ accountCode, ...l }) => ({ ...l, expenseAccountCode: accountCode })),
  }),
  newSettlement: ({ partyCode, date, allocations, ...rest }): Schemas["CreatePaymentRequest"] => ({
    ...rest,
    supplierCode: partyCode,
    paymentDate: date,
    allocations: allocations.map((a) => ({ billId: a.documentId, amount: a.amount })),
  }),
});
