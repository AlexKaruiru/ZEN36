/**
 * One description of a document or a list; pdf.ts and sheet.ts make the PDF, Excel and CSV from it. The screens only say what is
 * in it, so every file in the system looks the same. Amounts stay numbers and days stay "2026-12-24" until a file shows them.
 */
export type CellValue = string | number | null | undefined;
export type ColumnKind = "text" | "money" | "number" | "date";

export interface DocTable {
  title?: string;
  columns: { label: string; kind?: ColumnKind }[];
  /** `strong`: a subtotal. */
  rows: { cells: CellValue[]; strong?: boolean }[];
  total?: CellValue[];
}

export interface Doc {
  /** "Invoice", "VAT sales schedule". */
  title: string;
  /** "INV-000012". */
  number?: string;
  /** Without the ending; the default is the number or title. */
  fileName?: string;
  /** Empty ones are left out. */
  facts?: { label: string; value: CellValue | false }[];
  tables: DocTable[];
  /** Below the tables, on the right. */
  sums?: { label: string; value: number; strong?: boolean }[];
  notes?: (string | null | undefined)[];
  /** Bank account or paybill of the company below the sums: on what a customer still has to pay. */
  toPay?: boolean;
  /** Printed across every page: "NOT APPROVED". */
  mark?: string | null;
  /** Lines to sign on paper: "Received by". */
  sign?: string[];
  /** A till slip on a paper roll instead of A4. */
  slip?: boolean;
}

export interface Letterhead {
  name?: string | null;
  address?: string | null;
  phone?: string | null;
  email?: string | null;
  website?: string | null;
  taxPin?: string | null;
  paymentDetails?: string | null;
  /** A data URL. */
  logo?: string | null;
}

/** Who the papers are from (see letterhead.ts) and who makes them (SessionGuard). */
export const printing: { company: Letterhead; user: string } = { company: {}, user: "" };

export const isNumeric = (kind?: ColumnKind) => kind === "money" || kind === "number";

const unsafe = /[^\p{L}\p{N}._-]+/gu;
export const fileNameOf = (doc: Doc) =>
  (doc.fileName ?? doc.number ?? doc.title).replace(unsafe, "-").replace(/^[-.]+|-+$/g, "") || "document";

export const filledFacts = (doc: Doc) =>
  (doc.facts ?? []).flatMap(({ label, value }) =>
    value === null || value === undefined || value === false || value === "" ? [] : [{ label, value }],
  );
