// @vitest-environment node
import { writeFileSync } from "node:fs";
import ExcelJS from "exceljs";
import { expect, it } from "vitest";
import { StatusBadge } from "@/components/ui/badge";
import { type Doc, fileNameOf, printing } from "./document";
import { tableOf } from "./from-columns";
import { fitsPdf, pdfDefinition, pdfRowLimit, toPdf } from "./pdf";
import { sheetRows, toCsv, toExcel } from "./sheet";

const invoice: Doc = {
  title: "Invoice",
  number: "INV-000012",
  mark: "NOT APPROVED",
  facts: [
    { label: "Customer", value: "Lakeside Hotel" },
    { label: "Date", value: "2026-12-05" },
    { label: "Reference", value: null },
  ],
  tables: [
    {
      columns: [{ label: "Item" }, { label: "Quantity", kind: "number" }, { label: "Net", kind: "money" }],
      rows: [{ cells: ["=SUM(A1), “Śniadanie”", 2, 1250.5] }, { cells: ["Discount", 1, -50] }],
      total: ["Total", null, 1200.5],
    },
  ],
  sums: [{ label: "Total KES", value: 1200.5, strong: true }],
  notes: ["Thank you", null],
  sign: ["Received by"],
};

it("turns the columns of a list into a table: shown text, real amounts and days, no buttons", () => {
  const columns = [
    { accessorKey: "name", header: "Name" },
    { accessorKey: "on", header: "On", cell: () => "05 Dec 2026" },
    {
      accessorKey: "net",
      header: "Net",
      meta: { numeric: true },
      cell: ({ getValue }: { getValue: () => number }) => getValue().toFixed(2),
    },
    { id: "status", header: "Status", cell: () => <StatusBadge status="Pending" /> },
    {
      id: "party",
      header: "Party",
      cell: () => (
        <>
          Lakeside
          <span className="block text-xs">P051</span>
        </>
      ),
    },
    { id: "do", header: "Action", cell: () => <button type="button">Void</button> },
  ];
  expect(tableOf(columns, [{ name: "A", on: "2026-12-05", net: 1234.5 }])).toEqual({
    title: undefined,
    columns: [
      { label: "Name", kind: "text" },
      { label: "On", kind: "date" },
      { label: "Net", kind: "money" },
      { label: "Status", kind: "text" },
      { label: "Party", kind: "text" },
    ],
    rows: [{ cells: ["A", "2026-12-05", 1234.5, "Pending", "Lakeside, P051"] }],
  });
});

it("writes a CSV of the table only, with formulas made harmless", async () => {
  const bytes = new Uint8Array(await toCsv(invoice).arrayBuffer());
  expect([...bytes.slice(0, 3)]).toEqual([0xef, 0xbb, 0xbf]);
  expect(new TextDecoder().decode(bytes)).toBe(
    'Item,Quantity,Net\r\n"\'=SUM(A1), “Śniadanie”",2,1250.5\r\nDiscount,1,-50\r\nTotal,,1200.5\r\n',
  );
});

it("writes an Excel file with real numbers and days, and the same rows as the preview", async () => {
  const book = new ExcelJS.Workbook();
  await book.xlsx.load(await (await toExcel(invoice)).arrayBuffer());
  const sheet = book.worksheets[0] as ExcelJS.Worksheet;
  expect(sheet.name).toBe("INV-000012");
  expect(sheet.getCell("A1").value).toBe("Invoice INV-000012");
  expect(sheet.getCell("A2").value).toBe("NOT APPROVED");
  expect(sheet.getCell("B4").value).toEqual(new Date("2026-12-05T00:00:00Z"));
  expect(sheet.getCell("A7").value).toBe("=SUM(A1), “Śniadanie”"); // text, not a formula
  expect(sheet.getCell("C7").value).toBe(1250.5);
  expect(sheet.getCell("C7").numFmt).toBe("#,##0.00##");
  expect(sheet.getCell("C9").value).toBe(1200.5);
  expect(sheet.rowCount).toBe(sheetRows(invoice).length);
});

it("makes a PDF: A4, wide lists sideways, slips on a roll", async () => {
  printing.company = {
    name: "Zen Ltd",
    address: "12 Moi Avenue\nNairobi",
    phone: "0700 000000",
    email: "info@zen.test",
    taxPin: "P051234567A",
    logo: "data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAB4AAAAKCAIAAAAsFXl4AAAAF0lEQVR4nGMQiTpBI8QwavSo0aNGk4IAA2FrWMJAShsAAAAASUVORK5CYII=",
  };
  printing.user = "ann";
  const pdf = await toPdf(invoice);
  const text = Buffer.from(await pdf.arrayBuffer()).toString("latin1");
  expect(text.startsWith("%PDF-")).toBe(true);
  expect(text.match(/\/Type \/Page\b/g)).toHaveLength(1);
  if (process.env.PDF_OUT) writeFileSync(process.env.PDF_OUT, Buffer.from(await pdf.arrayBuffer()));

  const definition = pdfDefinition(invoice, "2026-12-24T16:00:00Z");
  expect(definition.watermark).toMatchObject({ text: "NOT APPROVED" });
  expect(JSON.stringify(definition.content)).toContain("1,250.50");
  expect(JSON.stringify(definition.content)).toContain(
    "12 Moi Avenue\\nNairobi\\n0700 000000  |  info@zen.test\\nPIN: P051234567A",
  );
  expect(JSON.stringify(definition.content)).toContain('"image":"data:image/png');
  expect(JSON.stringify(definition.content)).toContain("05 Dec 2026");
  expect(JSON.stringify(definition.content)).not.toContain("Reference");
  const columns = Array.from({ length: 9 }, (_, i) => ({ label: `C${i}` }));
  expect(pdfDefinition({ title: "Wide", tables: [{ columns, rows: [] }] }).pageOrientation).toBe("landscape");
  const slip = await toPdf({ ...invoice, slip: true });
  expect(slip.size).toBeGreaterThan(1000);
});

it("leaves very long lists to Excel, and makes file names every system takes", () => {
  const rows = Array.from({ length: pdfRowLimit + 1 }, () => ({ cells: ["x"] }));
  expect(fitsPdf({ title: "Long", tables: [{ columns: [{ label: "A" }], rows }] })).toBe(false);
  expect(fileNameOf({ title: "Profit and loss: Jan/Dec", tables: [] })).toBe("Profit-and-loss-Jan-Dec");
  expect(fileNameOf(invoice)).toBe("INV-000012");
});
