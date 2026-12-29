// @vitest-environment jsdom
import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import type { ReactNode } from "react";
import { beforeEach, expect, it, vi } from "vitest";
import type { CalendarEntry, Certificate, EtimsDocument, Obligation, TaxReturn } from "@/lib/api/tax/tax";
import { formatMonth, today } from "@/lib/format";
import { fakeBackend, show } from "@/test/harness";
import TaxCalendarScreen from "./calendar";
import CertificatesScreen from "./certificates";
import EtimsScreen from "./etims";
import ObligationsScreen, { lastMonth } from "./obligations";
import TaxReturnScreen from "./return";
import TaxReturnsScreen from "./returns";

const open = vi.fn();
let permissions: string[] = [];
let params: Record<string, string> = {};
const setTitle = vi.fn();
vi.mock("@/components/workspace/workspace", () => ({
  useWorkspace: () => ({ open, userName: "ann" }),
  useScreenTab: () => ({ params, setTitle, setUnsaved: () => {} }),
  useCan: (p: string) => permissions.includes(p),
  ScreenLink: (props: { href: string; children: ReactNode }) => <a {...props}>{props.children}</a>,
}));
const { answers, calls, sent } = fakeBackend();

const tax = "/api/v1/tax";
const vat: Obligation = {
  code: "VAT",
  name: "Value added tax",
  kind: "Vat",
  dueDay: 20,
  isActive: true,
  startsOn: null,
};
const paye: Obligation = { ...vat, code: "PAYE", name: "Pay as you earn", kind: "Manual", dueDay: 9 };
const vatReturn: TaxReturn = {
  obligationCode: "VAT",
  name: vat.name,
  kind: "Vat",
  dueDate: "2025-12-20",
  changed: false,
  period: "2025-11",
  status: "Draft",
  taxableSales: 100000,
  zeroRatedSales: 5000,
  exemptSales: 0,
  outputTax: 16000,
  taxablePurchases: 50000,
  inputTax: 8000,
  withholdingCredits: 2000,
  creditBroughtForward: 0,
  payable: 6000,
  creditCarriedForward: 0,
  acknowledgementNo: null,
  filedAt: null,
  filedBy: null,
  paymentReference: null,
  paidOn: null,
  warnings: [],
};
const certificate: Certificate = {
  id: "c1",
  direction: "Received",
  kind: "Vat",
  certificateNo: "WHV-1",
  date: "2026-11-25",
  partyPin: "P051",
  partyName: "County Hospital",
  invoiceNumber: "INV-1",
  grossAmount: 116000,
  taxWithheld: 2000,
  voidedBy: null,
  voidedAt: null,
  voidReason: null,
};
const invoice: EtimsDocument = {
  documentNumber: "INV-1",
  date: today(),
  customerName: "Lakeside Hotel",
  customerPin: null,
  net: 1000,
  tax: 160,
  status: "Pending",
  attempts: 0,
  lastError: null,
  controlNumber: null,
  sentAt: null,
};
const problem = (status: number) => ({ status, title: "No", detail: "No" });
const button = (name: string | RegExp) => screen.getByRole("button", { name });
const inRow = async (name: string) =>
  (await screen.findAllByRole("button", { name }))[0] as HTMLElement; /* table and cards */
const field = (name: RegExp) => screen.getByRole("textbox", { name });
const combo = (name: RegExp) => screen.getByRole("combobox", { name });
const inDialog = (name: string) => within(screen.getByRole("dialog")).getByRole("button", { name });
const closed = () => waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());

beforeEach(() => {
  open.mockReset();
  params = { code: "VAT", year: "2025", month: "11" };
  permissions = ["tax.view", "tax.manage", "tax.returns.prepare", "tax.returns.file", "tax.etims.send"];
});

it("shows what is still to do first, last year's too", async () => {
  const user = userEvent.setup();
  const entry = (code: string, status: CalendarEntry["status"], payable: number | null): CalendarEntry => ({
    obligationCode: code,
    name: code,
    period: "2025-12",
    dueDate: "2026-01-20",
    status,
    payable,
    acknowledgementNo: null,
  });
  const year = Number(today().slice(0, 4));
  answers({
    [`GET ${tax}/obligations`]: [vat],
    [`GET ${tax}/calendar`]: (asked: URLSearchParams) =>
      asked.get("year") === String(year - 1)
        ? [entry("LATE", "Overdue", null)]
        : [
            entry("UNPAID", "Filed", 10),
            entry("NOTHING OWED", "Filed", 0),
            entry("PAID", "Paid", 10),
            entry("LATER", "Upcoming", null),
          ],
  });
  show(<TaxCalendarScreen />);
  await user.click(await screen.findByRole("button", { name: "LATE" }));
  expect(open).toHaveBeenCalledWith("/tax/returns/LATE/2025/12");
  expect(button("UNPAID")).toBeVisible();
  for (const name of ["NOTHING OWED", "PAID", "LATER"])
    expect(screen.queryByRole("button", { name })).toBeNull();
  await user.selectOptions(combo(/^Show/), "Filed");
  await waitFor(() => expect(button("PAID")).toBeVisible());
  expect(screen.queryByRole("button", { name: "LATE" })).toBeNull();
});

it("offers the usual Kenyan taxes when there are none", async () => {
  const user = userEvent.setup();
  answers({
    [`GET ${tax}/obligations`]: [],
    [`GET ${tax}/calendar`]: [],
    [`POST ${tax}/obligations/kenya-defaults`]: [vat],
  });
  show(<TaxCalendarScreen />);
  await user.click(await screen.findByRole("button", { name: "Add Kenyan taxes" }));
  await user.click(inDialog("Add Kenyan taxes"));
  await closed();
  expect(calls()).toContain(`POST ${tax}/obligations/kenya-defaults?startsOn=${lastMonth()}`);
});

it("adds a tax and changes one", async () => {
  const user = userEvent.setup();
  answers({
    [`GET ${tax}/obligations`]: [vat],
    [`POST ${tax}/obligations`]: paye,
    [`PUT ${tax}/obligations/VAT`]: vat,
  });
  show(<ObligationsScreen />);
  await user.click(await screen.findByRole("button", { name: "New tax" }));
  await user.type(field(/^Name/), "Pay as you earn");
  await user.type(field(/^Code/), "paye");
  await user.clear(field(/^Due day/));
  await user.type(field(/^Due day/), "9");
  await user.click(button("Save tax"));
  await closed();
  expect(sent(`POST ${tax}/obligations`)).toEqual({
    code: "PAYE",
    name: "Pay as you earn",
    kind: "Manual",
    dueDay: 9,
    startsOn: lastMonth(),
  });
  await user.click(button("Value added tax"));
  await user.click(screen.getByRole("checkbox", { name: "We file this tax" }));
  await user.click(button("Save tax"));
  await closed();
  expect(sent(`PUT ${tax}/obligations/VAT`)).toEqual({
    name: "Value added tax",
    dueDay: 20,
    startsOn: null,
    isActive: false,
  });
});

it("opens a return to prepare by tax and month", async () => {
  const user = userEvent.setup();
  answers({ [`GET ${tax}/obligations`]: [vat, paye], [`GET ${tax}/returns`]: [vatReturn] });
  show(<TaxReturnsScreen />);
  await user.click(await screen.findByRole("button", { name: "Value added tax" }));
  expect(open).toHaveBeenCalledWith("/tax/returns/VAT/2025/11");
  await user.click(button("Prepare a return"));
  await user.selectOptions(combo(/^Tax/), "Pay as you earn");
  await user.click(button("Continue"));
  const [year, month] = lastMonth().split("-");
  expect(open).toHaveBeenLastCalledWith(`/tax/returns/PAYE/${year}/${Number(month)}`);
});

it("prepares a tax that is entered by hand", async () => {
  params = { code: "PAYE", year: "2025", month: "11" };
  const user = userEvent.setup();
  answers({
    [`GET ${tax}/obligations`]: [vat, paye],
    [`GET ${tax}/returns/PAYE/2025/11`]: problem(404),
    [`POST ${tax}/returns`]: { ...vatReturn, obligationCode: "PAYE", kind: "Manual" },
  });
  show(<TaxReturnScreen />);
  expect(await screen.findByText("This return is not prepared yet.")).toBeVisible();
  expect(screen.getByText("Due on 09 Dec 2025")).toBeVisible();
  expect(screen.queryByRole("button", { name: "Mark as filed" })).toBeNull();
  await user.click(button("Prepare"));
  await user.type(field(/^To pay/), "45,000");
  await user.click(inDialog("Prepare"));
  await closed();
  expect(sent(`POST ${tax}/returns`)).toEqual({
    obligationCode: "PAYE",
    year: 2025,
    month: 11,
    amount: 45000,
  });
});

it("starts from what payroll owes", async () => {
  params = { code: "PAYE", year: "2025", month: "11" };
  const user = userEvent.setup();
  answers({
    [`GET ${tax}/obligations`]: [vat, paye],
    [`GET ${tax}/returns/PAYE/2025/11`]: problem(404),
    [`GET ${tax}/returns/PAYE/2025/11/payroll-amount`]: { amount: 12345.6 },
    [`POST ${tax}/returns`]: { ...vatReturn, obligationCode: "PAYE", kind: "Manual" },
  });
  show(<TaxReturnScreen />);
  await user.click(await screen.findByRole("button", { name: "Prepare" }));
  expect(await screen.findByText("Payroll owes 12,345.60 for this month.")).toBeVisible();
  await user.click(inDialog("Prepare"));
  await closed();
  expect(sent(`POST ${tax}/returns`).amount).toBe(12345.6);
});

it("cannot prepare a month that has not ended", async () => {
  const now = today();
  params = { code: "VAT", year: now.slice(0, 4), month: String(Number(now.slice(5, 7))) };
  answers({
    [`GET ${tax}/obligations`]: [vat],
    [`GET ${tax}/returns/VAT/${params.year}/${params.month}`]: problem(404),
  });
  show(<TaxReturnScreen />);
  expect(await screen.findByText(/The month has not ended/)).toBeVisible();
  expect(screen.queryByRole("button", { name: "Prepare" })).toBeNull();
  expect(setTitle).toHaveBeenCalledWith(`Value added tax, ${formatMonth(now)}`);
});

it("shows how VAT is worked out, and files it", async () => {
  const user = userEvent.setup();
  answers({
    [`GET ${tax}/obligations`]: [vat],
    [`GET ${tax}/returns/VAT/2025/11`]: { ...vatReturn, warnings: ["No supplier PIN: BILL-1."] },
    [`GET ${tax}/returns/VAT/2025/11/documents`]: [
      {
        kind: "Purchase",
        number: "BILL-1",
        partyInvoiceNumber: null,
        date: "2025-11-08",
        partyName: "Jua Kali Works",
        partyPin: null,
        taxCode: "V16",
        taxRate: 16,
        net: 50000,
        tax: 8000,
      },
    ],
    [`POST ${tax}/returns/VAT/2025/11/file`]: vatReturn,
  });
  show(<TaxReturnScreen />);
  const how = within(await screen.findByRole("table", { name: "How it is worked out" }));
  expect(how.getByRole("row", { name: "VAT on purchases 50,000.00 -8,000.00" })).toBeVisible();
  expect(how.getByRole("row", { name: "Credit from the month before 0.00" })).toBeVisible(); // not "-0.00"
  expect(how.getByRole("row", { name: "To pay 6,000.00" })).toBeVisible();
  expect(screen.getByText("No supplier PIN: BILL-1.")).toBeVisible();
  expect((await screen.findAllByText("Missing"))[0]).toBeVisible();
  await user.click(button("Mark as filed"));
  await user.type(field(/^Acknowledgement/), " ACK-1 ");
  await user.click(inDialog("Mark as filed"));
  await closed();
  expect(sent(`POST ${tax}/returns/VAT/2025/11/file`)).toEqual({ acknowledgementNo: "ACK-1" });
});

it("does not file a draft whose figures changed", async () => {
  answers({
    [`GET ${tax}/obligations`]: [vat],
    [`GET ${tax}/returns/VAT/2025/11`]: { ...vatReturn, changed: true },
    [`GET ${tax}/returns/VAT/2025/11/documents`]: [],
  });
  show(<TaxReturnScreen />);
  expect(await screen.findByText(/changed after it was prepared/)).toBeVisible();
  expect(button("Mark as filed")).toBeDisabled();
  expect(button("Prepare again")).toBeEnabled();
});

it("records the payment of a filed return, but only for who may", async () => {
  const user = userEvent.setup();
  const filed = { ...vatReturn, status: "Filed", acknowledgementNo: "ACK-1", filedBy: "ben" };
  answers({
    [`GET ${tax}/obligations`]: [vat],
    [`GET ${tax}/returns/VAT/2025/11`]: filed,
    [`GET ${tax}/returns/VAT/2025/11/documents`]: [],
    [`POST ${tax}/returns/VAT/2025/11/pay`]: filed,
  });
  show(<TaxReturnScreen />);
  await user.click(await screen.findByRole("button", { name: "Record payment" }));
  await user.type(field(/^Payment reference/), "PRN-1");
  await user.click(inDialog("Record payment"));
  await closed();
  expect(sent(`POST ${tax}/returns/VAT/2025/11/pay`)).toEqual({ paymentReference: "PRN-1", paidOn: today() });
  expect(screen.queryByRole("button", { name: "Prepare again" })).toBeNull();
});

it("adds a certificate and voids a wrong one", async () => {
  const user = userEvent.setup();
  answers({
    [`GET ${tax}/certificates`]: [
      certificate,
      { ...certificate, id: "c2", certificateNo: "WHT-9", direction: "Issued" },
      {
        ...certificate,
        id: "c3",
        certificateNo: "OLD-1",
        voidedAt: "2026-11-26T08:00:00Z",
        voidReason: "Typo",
      },
    ],
    [`POST ${tax}/certificates`]: { ...certificate, direction: "Issued" },
    [`POST ${tax}/certificates/c1/void`]: certificate,
  });
  show(<CertificatesScreen />);
  expect((await screen.findAllByText("WHV-1"))[0]).toBeVisible();
  expect(screen.getAllByText("Typo")[0]).toBeVisible();
  expect(screen.queryByText("WHT-9")).toBeNull(); // to a supplier
  await user.click(button("New certificate"));
  expect(screen.getByText("Lowers the VAT you pay for that month.")).toBeVisible();
  await user.selectOptions(combo(/^Who held/), "We did, from what we paid a supplier");
  await user.selectOptions(combo(/^Tax/), "Income tax");
  await user.type(field(/^Certificate number/), "wht-10");
  fireEvent.change(screen.getByLabelText(/^Date/), { target: { value: "2026-11-20" } });
  await user.type(field(/^Supplier/), "Stationers Ltd");
  await user.type(field(/^PIN/), "p052");
  await user.type(field(/^Invoice amount/), "100,000");
  await user.type(field(/^Tax held back/), "5,000");
  await user.click(button("Save certificate"));
  await closed();
  expect(sent(`POST ${tax}/certificates`)).toEqual({
    direction: "Issued",
    kind: "IncomeTax",
    certificateNo: "WHT-10",
    date: "2026-11-20",
    partyName: "Stationers Ltd",
    partyPin: "P052",
    invoiceNumber: null,
    grossAmount: 100000,
    taxWithheld: 5000,
  });
  expect((await screen.findAllByText("WHT-9"))[0]).toBeVisible(); // the list went along to the suppliers
  await user.selectOptions(combo(/^Show/), "From customers");
  await user.click(await inRow("Void"));
  await user.type(field(/^Reason/), "Wrong amount");
  await user.click(inDialog("Void"));
  await closed();
  expect(sent(`POST ${tax}/certificates/c1/void`)).toEqual({ reason: "Wrong amount" });
});

it("queues and sends invoices, and frees those that failed too often", async () => {
  const user = userEvent.setup();
  answers({
    [`GET ${tax}/etims/setup`]: { enabled: true, simulated: true, pin: null, maxAttempts: 5 },
    [`GET ${tax}/etims`]: [
      invoice,
      { ...invoice, documentNumber: "INV-2", status: "Failed", attempts: 5, lastError: "Bad PIN" },
    ],
    [`POST ${tax}/etims/queue`]: { queued: 2, alreadyQueued: 0 },
    [`POST ${tax}/etims/send`]: { sent: 1, failed: 0, errors: [] },
    [`POST ${tax}/etims/retry`]: { retried: 1 },
  });
  show(<EtimsScreen />);
  expect((await screen.findAllByText("Bad PIN"))[0]).toBeVisible();
  expect(screen.getByText(/the control numbers are made up/)).toBeVisible();
  expect(screen.getByText(/Your own PIN is missing/)).toBeVisible();
  await user.click(button("Add invoices"));
  await user.click(inDialog("Add invoices"));
  await closed();
  expect(sent(`POST ${tax}/etims/queue`)).toEqual({ from: `${today().slice(0, 7)}-01`, to: today() });
  await user.click(button("Send"));
  await user.click(inDialog("Send"));
  await closed();
  await user.click(button("Allow new tries"));
  await user.click(inDialog("Allow new tries"));
  await closed();
  expect(calls()).toContain(`POST ${tax}/etims/retry`);
});

it("does not send while sending is switched off", async () => {
  answers({
    [`GET ${tax}/etims/setup`]: { enabled: false, simulated: false, pin: null, maxAttempts: 5 },
    [`GET ${tax}/etims`]: [invoice],
  });
  show(<EtimsScreen />);
  expect(await screen.findByText(/Sending is switched off/)).toBeVisible();
  expect((await screen.findAllByText("INV-1"))[0]).toBeVisible();
  expect(button("Send")).toBeDisabled();
});
