import { writeFileSync } from "node:fs";
import { expect, it } from "vitest";
import type { Sale, Shift } from "@/lib/api/pos/pos";
import type { GoodsReceipt, PurchaseOrder } from "@/lib/api/procurement/purchasing";
import type { Delivery, SalesOrder } from "@/lib/api/sales/selling";
import { type Doc, printing } from "@/lib/documents/document";
import { pdfDefinition, toPdf } from "@/lib/documents/pdf";
import { salePaper, shiftPaper } from "./pos/papers";
import { orderPaper as purchasePaper, receiptPaper } from "./procurement/papers";
import { deliveryPaper, orderPaper as salesPaper } from "./sales/papers";

const line = {
  lineNo: 1,
  itemCode: "RICE",
  description: "Rice 25 kg",
  quantity: 4,
  unitPrice: 3200,
  taxCode: "V16",
  net: 12800,
};
const order = {
  number: "PO-000001",
  status: "Approved",
  state: "Open",
  supplierCode: "S1",
  supplierName: "Mills Ltd",
  customerCode: "C1",
  customerName: "Lakeside",
  currencyCode: "KES",
  orderDate: "2026-12-05",
  expectedDate: null,
  reference: null,
  notes: "Deliver before noon",
  netTotal: 12800,
  createdBy: "ann",
  verifiedBy: "ben",
  lines: [line],
};
const goods = {
  number: "DN-000001",
  orderNumber: "SO-000001",
  date: "2026-12-06",
  warehouseCode: "MAIN",
  notes: null,
  status: "Approved",
  lines: [{ ...line, batches: [{ batch: "B7", expiryDate: "2027-03-31", quantity: 4 }] }],
};
const sale = {
  number: "S-000001",
  status: "Completed",
  soldAt: "2026-12-24T09:00:00Z",
  createdBy: "cashier",
  total: 3712,
  change: 288,
  lines: [{ lineNo: 1, description: "Rice 25 kg", quantity: 1, unitPrice: 3712, tax: 512, gross: 3712 }],
  payments: [{ methodCode: "CASH", reference: null, amount: 4000 }],
} as unknown as Sale;

const make = async (doc: Doc, name: string) => {
  const pdf = Buffer.from(await (await toPdf(doc)).arrayBuffer());
  if (process.env.PDF_OUT) writeFileSync(`${process.env.PDF_OUT}/${name}.pdf`, pdf);
  expect(pdf.subarray(0, 5).toString()).toBe("%PDF-");
  return JSON.stringify(pdfDefinition(doc).content);
};

it("prints orders with prices, and what goes with the goods without", async () => {
  printing.company = { name: "Zen Ltd" };
  expect(await make(purchasePaper(order as unknown as PurchaseOrder), "po")).toMatch(
    /Mills Ltd \(S1\).*12,800\.00/,
  );
  expect(await make(salesPaper(order as unknown as SalesOrder), "so")).toMatch(/Lakeside \(C1\).*12,800\.00/);
  expect(salesPaper({ ...order, state: "Cancelled" } as unknown as SalesOrder).mark).toBe("CANCELLED");
  const note = await make(deliveryPaper(goods as unknown as Delivery, "Lakeside"), "dn");
  expect(note).toMatch(/Lakeside.*Rice 25 kg/);
  expect(note).not.toContain("3,200");
  expect(await make(receiptPaper(goods as unknown as GoodsReceipt, "Mills Ltd"), "grn")).not.toContain(
    "3,200",
  );
});

it("prints a till slip and the cashier's shift", async () => {
  expect(await make(salePaper(sale), "slip")).toMatch(/3,712\.00.*512\.00.*4,000\.00.*288\.00/);
  expect(salePaper({ ...sale, status: "Voided" }).mark).toBe("VOIDED");
  const shift = {
    number: "SH-000001",
    tillCode: "T1",
    cashier: "cashier",
    openedAt: "2026-12-24T06:00:00Z",
    closedAt: null,
    openingFloat: 1000,
    salesCount: 1,
    voidedCount: 0,
    grossSales: 3712,
    cashTaken: 3712,
    payments: [{ methodCode: "CASH", kind: "Cash", amount: 4000 }],
    expectedCash: null, // hidden from a cashier who still has to count
  } as unknown as Shift;
  const paper = shiftPaper(shift);
  expect(paper.sums).toHaveLength(1);
  expect(await make(paper, "shift")).not.toContain("4,000.00");
});
