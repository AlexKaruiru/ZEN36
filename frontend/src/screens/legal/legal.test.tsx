// @vitest-environment jsdom
import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import type { ReactNode } from "react";
import { beforeEach, expect, it, vi } from "vitest";
import type { StoredDocument } from "@/lib/api/edms/documents";
import type { Contract, LegalCase, LegalFee, Obligation } from "@/lib/api/legal/legal";
import { addDays, today } from "@/lib/format";
import { fakeBackend, pick, show } from "@/test/harness";
import CaseScreen from "./case";
import ContractScreen from "./contract";
import ContractsScreen from "./contracts";
import ObligationScreen from "./obligation";
import ObligationsScreen from "./obligations";
import RemindersScreen from "./reminders";

const open = vi.fn();
let permissions: string[] = [];
vi.mock("@/components/workspace/workspace", () => ({
  useWorkspace: () => ({ open, userName: "ann" }),
  useScreenTab: () => ({ params: { id: "x1" }, setTitle: () => {}, setUnsaved: () => {} }),
  useCan: (p: string) => permissions.includes(p),
  ScreenLink: (props: { href: string; children: ReactNode }) => <a {...props}>{props.children}</a>,
}));
const { answers, calls, sent } = fakeBackend();
/** Each row is there twice: in the table, and as a card for phones. */
const inTable = async (name: string) => within(await screen.findByRole("table", { name }));

const legal = "/api/v1/legal";
const lease: Contract = {
  id: "x1",
  number: "LC-1",
  title: "Office lease",
  counterparty: "Riverside Properties",
  contractType: "Lease",
  owner: "ann",
  value: 1800000,
  currencyCode: "KES",
  startDate: "2026-01-01",
  endDate: addDays(today(), 60),
  noticeDays: 30,
  noticeDate: addDays(today(), 30),
  autoRenew: true,
  renewalTermMonths: 12,
  state: "Active",
  terminatedOn: null,
  terminationReason: null,
  status: "Approved",
  createdBy: "ann",
  verifiedBy: "bob",
  verifiedAt: "2026-01-01T08:00:00Z",
  verifierRemarks: null,
  renewals: [],
};
const waiting: Contract = {
  ...lease,
  id: "c2",
  number: "LC-2",
  title: "Security guards",
  state: "PendingApproval",
  status: "Pending",
  createdBy: "bob",
  verifiedBy: null,
  noticeDate: null,
  endDate: null,
  autoRenew: false,
  renewalTermMonths: null,
};
const dispute: LegalCase = {
  id: "x1",
  number: "CASE-1",
  title: "Unpaid delivery claim",
  caseType: "Commercial",
  forum: "Milimani Court",
  courtReference: "E101",
  opposingParty: "Coastline Haulage",
  ourRole: "Defendant",
  counsel: "Wanjiku",
  exposure: 650000,
  openedOn: "2026-10-01",
  closedOn: null,
  outcome: null,
  feesTotal: 98600,
  events: [
    {
      eventDate: "2026-11-01",
      description: "Defence filed",
      nextActionOn: "2026-12-01",
      nextAction: "Mention",
      createdBy: "ann",
    },
    {
      eventDate: "2026-11-20",
      description: "Letter sent",
      nextActionOn: null,
      nextAction: null,
      createdBy: "ann",
    },
  ],
};
const permit: Obligation = {
  id: "x1",
  number: "OBL-1",
  title: "Business permit",
  authority: "County",
  owner: "Ann",
  frequency: "Annually",
  nextDueDate: "2026-01-31",
  completions: [
    {
      dueDate: "2025-01-31",
      completedOn: "2025-02-03",
      late: true,
      note: null,
      evidenceReference: "R-7",
      createdBy: "ann",
    },
  ],
};
const vat = {
  ...permit,
  id: "o2",
  number: "OBL-2",
  title: "Data registration",
  owner: "bob",
  nextDueDate: null,
};
const fee: LegalFee = {
  id: "f1",
  number: "FEE-1",
  caseId: "x1",
  contractId: null,
  supplierCode: "S004",
  supplierInvoiceNumber: "WPA-1",
  invoiceDate: "2026-12-10",
  description: "Drafting the defence",
  amount: 85000,
  expenseAccountCode: "6300",
  taxCode: "V16",
  billId: "b1",
  billNumber: "BILL-9",
  grossTotal: 98600,
};
const signed: StoredDocument = {
  id: "d1",
  number: "DOC-1",
  title: "Signed lease",
  folderId: null,
  category: null,
  tags: [],
  retainUntil: null,
  legalHold: false,
  archivedAt: null,
  currentVersion: 1,
  createdBy: "ann",
  createdAt: "2026-12-01T08:00:00Z",
  versions: [
    {
      versionNo: 1,
      fileName: "lease.pdf",
      contentType: "application/pdf",
      sizeBytes: 2048,
      sha256: "x",
      comment: null,
      createdBy: "ann",
      createdAt: "2026-12-01T08:00:00Z",
    },
  ],
  links: [
    { id: "l0", module: "legal", recordType: "legal.case", recordId: "x1" },
    { id: "l1", module: "legal", recordType: "legal.contract", recordId: "x1" },
  ],
};
const choices = {
  people: [
    { code: "ann", name: "Ann" },
    { code: "bob", name: "Bob" },
  ],
  suppliers: [{ code: "S004", name: "Wanjiku Advocates" }],
  expenseAccounts: [
    { code: "6300", name: "Legal fees" },
    { code: "6100", name: "Rent" },
  ],
  taxCodes: [{ code: "V16", name: "VAT 16%" }],
  feesAccountCode: "6300",
  currencyCode: "KES",
};
const base = {
  [`GET ${legal}/choices`]: choices,
  [`GET ${legal}/contracts`]: [waiting, lease],
  [`GET ${legal}/contracts/x1`]: lease,
  [`GET ${legal}/cases`]: [dispute],
  [`GET ${legal}/cases/x1`]: dispute,
  [`GET ${legal}/obligations`]: [permit, vat],
  [`GET ${legal}/fees`]: [],
  "GET /api/v1/edms/documents": [signed],
  "GET /api/v1/edms/folders": [],
};

beforeEach(() => {
  open.mockClear();
  permissions = [
    "legal.contracts.manage",
    "legal.cases.manage",
    "legal.obligations.manage",
    "legal.fees.create",
  ];
});

it("lists contracts and finds those whose notice is due soon", async () => {
  answers(base);
  show(<ContractsScreen />);
  const user = userEvent.setup();
  const table = await inTable("Contracts");
  expect(table.getByText("Security guards")).toBeVisible();
  expect(table.getByText("Waiting for approval")).toBeVisible();
  await user.selectOptions(screen.getByRole("combobox", { name: "Show" }), "ending");
  expect(screen.queryByText("Security guards")).toBeNull();
  await user.click(table.getByRole("button", { name: "Office lease" }));
  expect(open).toHaveBeenCalledWith("/legal/contracts/x1");
});

it("adds a contract that renews by itself, in the usual currency", async () => {
  answers({ ...base, [`POST ${legal}/contracts`]: { ...waiting, id: "c3" } });
  show(<ContractsScreen />);
  const user = userEvent.setup();
  await user.click(await screen.findByRole("button", { name: "New contract" }));
  const dialog = within(screen.getByRole("dialog"));
  await user.type(dialog.getByLabelText(/^Title/), " Internet ");
  await user.type(dialog.getByLabelText(/^Other party/), "Savanna Networks");
  await user.type(dialog.getByLabelText(/^Value/), "240,000");
  await waitFor(() => expect(dialog.getByLabelText(/^Currency/)).toHaveValue("KES"));
  fireEvent.change(dialog.getByLabelText(/^Starts/), { target: { value: "2027-01-01" } });
  fireEvent.change(dialog.getByLabelText(/^Ends/), { target: { value: "2027-12-31" } });
  await user.click(dialog.getByRole("switch", { name: /Renews by itself/ }));
  await user.click(dialog.getByRole("button", { name: "Save contract" }));
  await waitFor(() => expect(open).toHaveBeenCalledWith("/legal/contracts/c3"));
  expect(sent(`POST ${legal}/contracts`)).toEqual({
    title: "Internet",
    counterparty: "Savanna Networks",
    contractType: null,
    owner: "ann",
    value: 240000,
    currencyCode: "KES",
    startDate: "2027-01-01",
    endDate: "2027-12-31",
    noticeDays: 30,
    autoRenew: true,
    renewalTermMonths: 12,
  });
});

it("lets someone else approve a waiting contract, or correct it, but not renew it", async () => {
  permissions.push("legal.contracts.approve");
  answers({
    ...base,
    [`GET ${legal}/contracts/x1`]: { ...waiting, id: "x1" },
    [`PUT ${legal}/contracts/x1`]: waiting,
    [`POST ${legal}/contracts/x1/approve`]: lease,
  });
  show(<ContractScreen />);
  const user = userEvent.setup();
  await user.click(await screen.findByRole("button", { name: "Edit" }));
  const dialog = within(screen.getByRole("dialog"));
  const party = dialog.getByLabelText(/^Other party/);
  await user.clear(party);
  await user.type(party, "Simba Guards");
  await user.click(dialog.getByRole("button", { name: "Save contract" }));
  await waitFor(() =>
    expect(sent(`PUT ${legal}/contracts/x1`)).toMatchObject({
      counterparty: "Simba Guards",
      endDate: null,
      renewalTermMonths: null,
    }),
  );
  await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
  expect(screen.queryByRole("button", { name: "Renew" })).toBeNull();
  await user.click(screen.getByRole("button", { name: "Approve" }));
  await user.click(within(screen.getByRole("dialog")).getByRole("button", { name: "Approve" }));
  await waitFor(() => expect(calls()).toContain(`POST ${legal}/contracts/x1/approve`));
});

it("renews by the usual term, and terminates with a reason", async () => {
  answers({
    ...base,
    [`POST ${legal}/contracts/x1/renew`]: lease,
    [`POST ${legal}/contracts/x1/terminate`]: lease,
  });
  show(<ContractScreen />);
  const user = userEvent.setup();
  await user.click(await screen.findByRole("button", { name: "Renew" }));
  await user.click(within(screen.getByRole("dialog")).getByRole("button", { name: "Renew" }));
  await waitFor(() =>
    expect(sent(`POST ${legal}/contracts/x1/renew`)).toEqual({ newEndDate: null, note: null }),
  );
  await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
  await user.click(screen.getByRole("button", { name: "Terminate" }));
  const dialog = within(screen.getByRole("dialog"));
  await user.type(dialog.getByLabelText(/^Reason/), "Moved office");
  await user.click(dialog.getByRole("button", { name: "Terminate" }));
  await waitFor(() =>
    expect(sent(`POST ${legal}/contracts/x1/terminate`)).toEqual({
      terminatedOn: today(),
      reason: "Moved office",
    }),
  );
});

it("says that a contract has ended and its renewal is not recorded yet", async () => {
  answers({ ...base, [`GET ${legal}/contracts/x1`]: { ...lease, state: "Expired" } });
  show(<ContractScreen />);
  expect(await screen.findByText(/Record the renewal/)).toBeVisible();
  expect(screen.getByRole("button", { name: "Renew" })).toBeVisible();
  expect(screen.queryByRole("button", { name: "Terminate" })).toBeNull();
});

it("shows files only to who may see documents; attaches one and detaches the right link", async () => {
  answers(base);
  const { unmount } = show(<ContractScreen />);
  await screen.findByText("Riverside Properties");
  expect(screen.queryByText("Files")).toBeNull();
  expect(calls().some((c) => c.includes("/edms/"))).toBe(false);
  unmount();

  permissions.push("edms.documents.view", "edms.documents.upload", "edms.documents.manage");
  answers({
    ...base,
    "POST /api/v1/edms/documents": signed,
    "DELETE /api/v1/edms/documents/d1/links/l1": signed,
  });
  show(<ContractScreen />);
  const user = userEvent.setup();
  expect((await inTable("Files")).getByRole("link", { name: "Signed lease" })).toHaveAttribute(
    "href",
    "/edms/documents/d1",
  );
  await user.click(screen.getByRole("button", { name: "Attach a file" }));
  const dialog = within(screen.getByRole("dialog"));
  const file = new File(["hello"], "Addendum one.txt", { type: "text/plain" });
  await user.upload(dialog.getByLabelText(/^File/), file);
  expect(dialog.getByLabelText(/^Title/)).toHaveValue("Addendum one");
  await user.click(dialog.getByRole("button", { name: "Attach a file" }));
  await waitFor(() =>
    expect(sent("POST /api/v1/edms/documents")).toMatchObject({
      title: "Addendum one",
      module: "legal",
      recordType: "legal.contract",
      recordId: "x1",
    }),
  );
  await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
  await user.click((await inTable("Files")).getByRole("button", { name: "Detach" }));
  await user.click(within(screen.getByRole("dialog")).getByRole("button", { name: "Detach" }));
  await waitFor(() => expect(calls()).toContain("DELETE /api/v1/edms/documents/d1/links/l1"));
});

it("shows the next step of a case and adds another", async () => {
  answers({ ...base, [`POST ${legal}/cases/x1/events`]: dispute });
  show(<CaseScreen />);
  const user = userEvent.setup();
  // The latest step names no date, so the one before it still counts; its day is past.
  const next = (await screen.findByText("Next step")).nextElementSibling;
  expect(next).toHaveTextContent(/01 Dec 2026.*Mention/);
  await user.click(screen.getByRole("button", { name: "Add step" }));
  const dialog = within(screen.getByRole("dialog"));
  await user.type(dialog.getByLabelText(/^What happened/), "Hearing held");
  await user.type(dialog.getByLabelText(/^What comes next/), "Judgment");
  await user.click(dialog.getByRole("button", { name: "Save step" }));
  expect(calls()).not.toContain(`POST ${legal}/cases/x1/events`); // no date for what comes next
  fireEvent.change(dialog.getByLabelText(/^Next date/), { target: { value: "2027-02-01" } });
  await user.click(dialog.getByRole("button", { name: "Save step" }));
  await waitFor(() =>
    expect(sent(`POST ${legal}/cases/x1/events`)).toEqual({
      eventDate: today(),
      description: "Hearing held",
      nextActionOn: "2027-02-01",
      nextAction: "Judgment",
    }),
  );
});

it("books a lawyer's invoice to the usual account; a closed case cannot be changed", async () => {
  answers({ ...base, [`GET ${legal}/fees`]: [fee], [`POST ${legal}/fees`]: fee });
  const { unmount } = show(<CaseScreen />);
  const user = userEvent.setup();
  expect((await inTable("Lawyers' fees")).getByText("BILL-9")).toBeVisible();
  expect(screen.queryByRole("link", { name: "BILL-9" })).toBeNull(); // may not open bills
  await user.click(screen.getByRole("button", { name: "Add lawyer's invoice" }));
  const dialog = within(screen.getByRole("dialog"));
  await pick(user, dialog.getByRole("combobox", { name: /^Lawyer/ }), "wanj");
  await user.type(dialog.getByLabelText(/^Their invoice number/), "WPA-2");
  await user.type(dialog.getByLabelText(/^For/), "Hearing");
  await user.type(dialog.getByLabelText(/^Amount before tax/), "20,000");
  await user.selectOptions(dialog.getByLabelText(/^Tax code/), "V16");
  await user.click(dialog.getByRole("button", { name: "Add invoice" }));
  await waitFor(() =>
    expect(sent(`POST ${legal}/fees`)).toEqual({
      caseId: "x1",
      supplierCode: "S004",
      supplierInvoiceNumber: "WPA-2",
      invoiceDate: today(),
      description: "Hearing",
      amount: 20000,
      expenseAccountCode: "6300",
      taxCode: "V16",
    }),
  );
  unmount();

  permissions.push("fin.ap.view");
  answers({
    ...base,
    [`GET ${legal}/fees`]: [fee],
    [`GET ${legal}/cases/x1`]: { ...dispute, closedOn: "2026-12-01", outcome: "Settled" },
  });
  show(<CaseScreen />);
  expect(await screen.findByText("Settled")).toBeVisible();
  expect((await inTable("Lawyers' fees")).getByRole("link", { name: "BILL-9" })).toBeVisible();
  expect(screen.queryByRole("button", { name: "Add step" })).toBeNull();
  expect(screen.queryByText("Next step")).toBeNull();
});

it("lists my obligations whatever the capitals, and those that are late", async () => {
  answers(base);
  show(<ObligationsScreen />);
  const user = userEvent.setup();
  const table = await inTable("Obligations");
  expect(table.getByText("Business permit")).toBeVisible();
  expect(table.queryByText("Data registration")).toBeNull(); // finished
  const views = screen.getByRole("combobox", { name: "Show" });
  await user.selectOptions(views, "mine");
  expect(table.getByText("Business permit")).toBeVisible();
  await user.selectOptions(views, "done");
  expect(table.getByText("Data registration")).toBeVisible();
  expect(table.queryByText("Business permit")).toBeNull();
});

it("marks an obligation as done and changes the next date", async () => {
  answers({
    ...base,
    [`POST ${legal}/obligations/x1/complete`]: permit,
    [`PUT ${legal}/obligations/x1`]: permit,
  });
  show(<ObligationScreen />);
  const user = userEvent.setup();
  await user.click(await screen.findByRole("button", { name: "Mark as done" }));
  let dialog = within(screen.getByRole("dialog"));
  await user.type(dialog.getByLabelText(/^Receipt or reference/), "R-8");
  await user.click(dialog.getByRole("button", { name: "Mark as done" }));
  await waitFor(() =>
    expect(sent(`POST ${legal}/obligations/x1/complete`)).toEqual({
      completedOn: today(),
      evidenceReference: "R-8",
      note: null,
    }),
  );
  await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
  await user.click(screen.getByRole("button", { name: "Edit" }));
  dialog = within(screen.getByRole("dialog"));
  fireEvent.change(dialog.getByLabelText(/^Next due date/), { target: { value: "2027-03-31" } });
  await user.click(dialog.getByRole("button", { name: "Save obligation" }));
  await waitFor(() =>
    expect(sent(`PUT ${legal}/obligations/x1`)).toEqual({
      title: "Business permit",
      authority: "County",
      owner: "Ann",
      frequency: "Annually",
      nextDueDate: "2027-03-31",
    }),
  );
});

it("opens the record behind a reminder and looks further ahead", async () => {
  answers({
    ...base,
    [`GET ${legal}/reminders`]: (q: URLSearchParams) => [
      {
        kind: "CaseAction",
        id: "x1",
        number: "CASE-1",
        title: `Within ${q.get("days") ?? "usual"}`,
        dueDate: "2026-12-01",
        overdue: true,
        detail: "Mention",
      },
    ],
  });
  show(<RemindersScreen />);
  const user = userEvent.setup();
  await user.click((await inTable("Reminders")).getByRole("button", { name: "Within usual" }));
  expect(open).toHaveBeenCalledWith("/legal/cases/x1");
  await user.selectOptions(screen.getByRole("combobox", { name: "Show" }), "90");
  await waitFor(async () => expect((await inTable("Reminders")).getByText("Within 90")).toBeVisible());
});
