// @vitest-environment jsdom
import { screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import ExcelJS from "exceljs";
import { beforeEach, expect, it, vi } from "vitest";
import { fakeBackend, show } from "@/test/harness";
import { ImportCustomers, ImportEmployees } from ".";
import {
  accountsImport,
  customersImport,
  employeesImport,
  importKinds,
  itemsImport,
  studentsImport,
} from "./kinds";
import { findColumns, makeTemplate, readRows, readSheets, toShare } from "./read-rows";

const open = vi.hoisted(() => vi.fn());
vi.mock("@/components/workspace/workspace", () => ({ useWorkspace: () => ({ open }) }));

const { answers, calls, sent } = fakeBackend();
beforeEach(() => open.mockReset());

const csv = (text: string | Uint8Array<ArrayBuffer>, name = "list.csv") => new File([text], name);
async function excel(fill: (sheet: ExcelJS.Worksheet, book: ExcelJS.Workbook) => void) {
  const book = new ExcelJS.Workbook();
  fill(book.addWorksheet("One"), book);
  return new File([await book.xlsx.writeBuffer()], "list.xlsx");
}
async function read(kind: (typeof importKinds)[number], file: File, shared = {}) {
  const found = findColumns(kind, await readSheets(file));
  if (!found) throw new Error("no headings");
  return { found, ...readRows(kind, found, shared) };
}

it("reads an Excel file with its own headings, real dates, formulas and codes with zeros", async () => {
  const file = await excel((sheet) => {
    sheet.addRow(["Staff of the head office"]);
    sheet.addRow([]);
    sheet.addRow(["Payroll No.", "Employee Name", "Dept", "Date Hired", "Basic Pay (KES)", "Bank"]);
    const row = sheet.addRow([7, "Achieng Otieno", "Finance", new Date("2024-03-01T00:00:00Z"), 0, "KCB"]);
    row.getCell(1).numFmt = "0000";
    row.getCell(5).value = { formula: "80000+5000", result: 85000 };
    sheet.addRow([]);
    sheet.addRow([
      "E9",
      { richText: [{ text: "Brian " }, { text: "Mwangi" }] },
      null,
      "31/12/2025",
      "1,200.50",
    ]);
  });
  const { found, rows, problems } = await read(employeesImport, file);
  expect(problems).toEqual([]);
  expect(found.unused).toEqual(["Bank"]);
  expect(rows).toEqual([
    {
      number: 4,
      values: {
        code: "0007",
        name: "Achieng Otieno",
        department: "Finance",
        jobTitle: null,
        hireDate: "2024-03-01",
        exitDate: null,
        basicSalary: 85000,
      },
    },
    {
      number: 6,
      values: {
        code: "E9",
        name: "Brian Mwangi",
        department: null,
        jobTitle: null,
        hireDate: "2025-12-31",
        exitDate: null,
        basicSalary: 1200.5,
      },
    },
  ]);
});

it("reads CSV as Excel on Windows writes it, and the words people use for a choice", async () => {
  const latin = Uint8Array.from("Code;Name;Type\r\n4100;Caf\u00e9;revenue\r\n", (c) => c.charCodeAt(0));
  expect((await read(accountsImport, csv(latin))).rows[0]?.values).toEqual({
    code: "4100",
    name: "Caf\u00e9",
    type: "Income",
  });
});

it("reads yes and no", async () => {
  const file = csv(
    "Code,Name,Unit,Perishable\nMILK,Milk,pkt,Y\nCUP,Cup,pcs,no\nPEN,Pen,pcs,\nINK,Ink,pcs,maybe",
  );
  const { rows, problems } = await read(itemsImport, file);
  expect(rows.map((r) => r.values.tracksBatches)).toEqual([true, false, null, null]);
  expect(problems).toContainEqual({
    row: 5,
    record: "INK",
    message: "Kept in batches: “maybe” is neither yes nor no.",
  });
});

it("names the row, the record and the column of everything it cannot send", async () => {
  const { problems } = await read(
    studentsImport,
    csv(
      "Adm No,First name,Surname,Class,Year,Admitted on,Sex,DOB\n\nS1,Wanjiru,Kamau,G4E,2027,2027-01-05,x,31/02/2016\nS2,,Kamau,G4E,soon,2027-01-05,,",
    ),
  );
  expect(problems).toEqual([
    { row: 3, record: "S1", message: "Gender: “x” is not one of Girl, Boy." },
    {
      row: 3,
      record: "S1",
      message: "Date of birth: “31/02/2016” is not a date. The day comes before the month.",
    },
    { row: 4, record: "S2", message: "First name is missing." },
    { row: 4, record: "S2", message: "Year: “soon” is not a whole number." },
  ]);
});

it("takes what is typed once for rows that say nothing themselves", async () => {
  const file = csv("Code,Name,Currency\nA,Mara,USD\nB,Naivasha,");
  const { found, rows, problems } = await read(customersImport, file, {
    currencyCode: "KES",
    paymentTermsDays: "30 days",
    receivableAccountCode: "1200",
  });
  expect((await read(customersImport, file)).untyped).toEqual(
    new Set(["currencyCode", "paymentTermsDays", "receivableAccountCode"]),
  );
  expect((await read(customersImport, file)).problems).toEqual([]);
  expect(toShare(customersImport, found).map((c) => c.key)).toEqual([
    "currencyCode",
    "paymentTermsDays",
    "receivableAccountCode",
  ]);
  expect(problems).toEqual([]);
  expect(rows.map((r) => [r.values.currencyCode, r.values.paymentTermsDays])).toEqual([
    ["USD", 30],
    ["KES", 30],
  ]);
});

it.each(importKinds.map((k) => [k.route, k] as const))(
  "understands its own template: %s",
  async (_, kind) => {
    const book = new ExcelJS.Workbook();
    await book.xlsx.load(await (await makeTemplate(kind)).arrayBuffer());
    book.worksheets[0]?.addRow(kind.columns.map((c) => c.example));
    const { found, rows, problems } = await read(kind, new File([await book.xlsx.writeBuffer()], "t.xlsx"));
    expect(found.unused).toEqual([]);
    expect(Object.keys(found.at)).toHaveLength(kind.columns.length);
    expect(new Set(Object.values(found.at)).size).toBe(kind.columns.length);
    expect(problems).toEqual([]);
    expect(rows).toHaveLength(1);
  },
);

it("checks first, shows what the backend refuses by its row in the file, then imports", async () => {
  const user = userEvent.setup();
  const route = "POST /api/v1/ledger/ar/customers/import";
  let refuse = true;
  answers({
    [route]: (_: unknown, body: unknown) => {
      const { checkOnly, rows } = body as { checkOnly: boolean; rows: unknown[] };
      const problems = refuse ? [{ row: 2, code: "customer.duplicate", message: "Code B is taken." }] : [];
      return { saved: !checkOnly && !refuse, rows: rows.length, problems };
    },
  });
  show(<ImportCustomers />);
  const text = "Code,Name,Currency,Terms,Receivable account\nA,Mara,KES,30,1200\n\nB,Naivasha,KES,30,1200";
  await user.upload(screen.getByLabelText("File"), csv(text));
  await user.click(await screen.findByRole("button", { name: "Check the rows: 2" }));
  expect((await screen.findAllByText("Code B is taken."))[0]).toBeInTheDocument();
  expect(screen.getByText("To correct: 1")).toBeInTheDocument();
  expect(screen.getAllByText("4")[0]).toBeInTheDocument(); // row 3 is blank
  expect(screen.queryByRole("button", { name: /^Import the/ })).toBeNull();

  refuse = false;
  await user.upload(screen.getByLabelText("File"), csv(text.replace("B,", "C,")));
  await user.click(await screen.findByRole("button", { name: "Check the rows: 2" }));
  await user.click(await screen.findByRole("button", { name: "Import the rows: 2" }));
  expect(await screen.findByText("Imported: 2")).toBeInTheDocument();
  expect(calls().filter((c) => c === route)).toHaveLength(3);
  expect(sent(route)).toMatchObject({ checkOnly: false, rows: [{ code: "A" }, { code: "C" }] });
  await user.click(screen.getByRole("button", { name: "Open Customers" }));
  expect(open).toHaveBeenCalledWith("/ledger/receivables/customers");
});

it("says so when a file is no list, and sends nothing with mistakes in it", async () => {
  const user = userEvent.setup();
  answers({});
  show(<ImportEmployees />);
  const choose = (file: File) => user.upload(screen.getByLabelText("File"), file);
  await choose(csv("PK\0\0", "broken.xlsx"));
  expect(await screen.findByText(/cannot be read/)).toBeInTheDocument();
  await choose(csv("one,two\n1,2"));
  expect(await screen.findByText(/No row of headings/)).toBeInTheDocument();
  await choose(csv("Staff number,Name,Started on,Basic salary\nE1,Achieng,yesterday,5"));
  await waitFor(() => expect(screen.getByRole("button", { name: "Check the rows: 1" })).toBeDisabled());
  expect(calls()).toEqual([]);
});
