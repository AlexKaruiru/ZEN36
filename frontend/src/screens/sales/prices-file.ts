import type { NewPrice } from "@/lib/api/sales/quotes";
import { columnsOf, parseDelimited, readSigned } from "@/lib/delimited";

/** Column names people use, best first. */
const names = {
  item: ["item code", "item", "code", "sku", "product code", "product"],
  price: ["unit price", "price", "selling price", "new price", "rate"],
  from: ["from quantity", "min quantity", "minimum quantity", "quantity", "min qty", "qty"],
};

export interface PricesFile {
  prices: NewPrice[];
  /** Rows that cannot be read; nothing is sent until they are gone. */
  problems: { row: number; reason: "item" | "price" | "quantity" }[];
  /** No row with the column names was found. */
  noHeader: boolean;
}

/** Reads prices saved as CSV or copied from a spreadsheet: item code, price and, if wanted, from which quantity. */
export function readPrices(text: string, effectiveFrom: string, known: ReadonlySet<string>): PricesFile {
  const rows = parseDelimited(text);
  const file: PricesFile = { prices: [], problems: [], noHeader: false };
  const headerAt = rows.findIndex((row) => {
    const c = columnsOf(row, names);
    return c.item !== undefined && c.price !== undefined;
  });
  if (headerAt < 0) return { ...file, noHeader: rows.length > 0 };
  const columns = columnsOf(rows[headerAt] ?? [], names);
  rows.slice(headerAt + 1).forEach((cells, i) => {
    const cell = (name: keyof typeof names) => cells[columns[name] ?? -1] ?? "";
    const itemCode = cell("item").toUpperCase();
    if (!cell("price")) return; // an item without a price: left as it is
    const unitPrice = readSigned(cell("price"));
    const minQuantity = cell("from") ? readSigned(cell("from")) : 0;
    const reason = !known.has(itemCode)
      ? "item"
      : !(unitPrice >= 0)
        ? "price"
        : !(minQuantity >= 0)
          ? "quantity"
          : null;
    if (reason) file.problems.push({ row: headerAt + i + 2, reason });
    else file.prices.push({ itemCode, minQuantity, effectiveFrom, unitPrice });
  });
  return file;
}
