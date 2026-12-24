// @vitest-environment jsdom
import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import type { ReactNode } from "react";
import { beforeEach, expect, it, vi } from "vitest";
import type { Activity, CrmAccount, Lead, Opportunity, Ticket } from "@/lib/api/crm/crm";
import { today } from "@/lib/format";
import { fakeBackend, pick, show } from "@/test/harness";
import CrmAccountScreen from "./account";
import CrmAccountsScreen from "./accounts";
import ActivitiesScreen from "./activities";
import LeadScreen from "./lead";
import OpportunitiesScreen from "./opportunities";
import OpportunityScreen from "./opportunity";
import PipelineScreen from "./pipeline";
import TicketScreen from "./ticket";
import TicketsScreen from "./tickets";

const open = vi.fn();
let permissions: string[] = [];
const setTitle = vi.fn();
vi.mock("@/components/workspace/workspace", () => ({
  useWorkspace: () => ({ open, userName: "ann" }),
  useScreenTab: () => ({ params: { id: "x1" }, setTitle, setUnsaved: () => {} }),
  useCan: (p: string) => permissions.includes(p),
  ScreenLink: (props: { href: string; children: ReactNode }) => <a {...props}>{props.children}</a>,
}));
const { answers, calls, sent } = fakeBackend();

const crm = "/api/v1/crm";
const hotel: CrmAccount = {
  id: "x1",
  name: "Lakeside Hotel",
  industry: "Hospitality",
  email: "info@lakeside.test",
  phone: "+254700100100",
  website: null,
  owner: "ann",
  customerCode: "C001",
  createdBy: "ann",
  createdAt: "2026-12-01T08:00:00Z",
};
const clinic: CrmAccount = { ...hotel, id: "a2", name: "Baraka Clinics", owner: "bob", customerCode: null };
const lead: Lead = {
  id: "x1",
  number: "LD-1",
  fullName: "Joyce Muthoni",
  company: "baraka clinics",
  email: null,
  phone: null,
  source: "Website",
  owner: "ann",
  estimatedValue: 350000,
  status: "New",
  disqualifyReason: null,
  accountId: null,
  contactId: null,
  opportunityId: null,
  createdAt: "2026-12-01T08:00:00Z",
};
const deal: Opportunity = {
  id: "x1",
  number: "OP-1",
  accountId: "x1",
  accountName: "Lakeside Hotel",
  title: "Booking system",
  amount: 1000,
  currencyCode: "KES",
  stage: "Proposal",
  probability: 50,
  weightedAmount: 500,
  expectedClose: "2026-01-31",
  owner: "Ann",
  closedOn: null,
  lostReason: null,
  history: [],
};
const others = { ...deal, id: "o2", title: "Stock control", owner: "bob", expectedClose: null };
const won: Opportunity = { ...deal, id: "o3", title: "Training", stage: "Won", closedOn: "2026-11-30" };
const call: Activity = {
  id: "c1",
  kind: "Call",
  subject: "Ask about campuses",
  notes: null,
  dueOn: "2026-12-01",
  assignedTo: "ann",
  leadId: null,
  accountId: null,
  opportunityId: "x1",
  doneOn: null,
  outcome: null,
  overdue: true,
  about: "Booking system",
};
const note: Activity = {
  ...call,
  id: "c2",
  kind: "Note",
  subject: "Board decides",
  assignedTo: null,
  doneOn: "2026-12-02",
  overdue: false,
};
const ticket: Ticket = {
  id: "x1",
  number: "TK-1",
  accountId: "x1",
  accountName: "Lakeside Hotel",
  contactId: "p1",
  contactName: "Mary Akinyi",
  subject: "Printer offline",
  description: "Since this morning",
  category: "Hardware",
  priority: "High",
  status: "Open",
  assignedTo: null,
  openedAt: "2026-12-01T08:00:00Z",
  dueAt: "2026-12-01T16:00:00Z",
  resolvedAt: null,
  resolution: null,
  overdue: true,
  comments: [
    { body: "Asked for the model", isInternal: true, writtenAt: "2026-12-01T09:00:00Z", createdBy: "bob" },
  ],
};
const choices = {
  people: [
    { code: "ann", name: "Ann Wanjiku" },
    { code: "bob", name: "Bob Otieno" },
  ],
  currencyCode: "KES",
};
const lists = {
  [`GET ${crm}/choices`]: choices,
  [`GET ${crm}/accounts`]: [hotel, clinic],
  [`GET ${crm}/leads`]: [lead],
  [`GET ${crm}/opportunities`]: [deal, others, won],
  [`GET ${crm}/activities`]: [call, note],
  [`GET ${crm}/tickets`]: [ticket, { ...ticket, id: "t2", subject: "Old one", status: "Closed" }],
  [`GET ${crm}/contacts`]: [
    { id: "p1", accountId: "x1", fullName: "Mary Akinyi", jobTitle: "Manager", email: null, phone: null },
  ],
};

const button = (name: string | RegExp) => screen.getByRole("button", { name });
const inDialog = (name: string | RegExp) => within(screen.getByRole("dialog")).getByRole("button", { name });
const inRow = async (name: string) => (await screen.findAllByRole("button", { name }))[0] as HTMLElement;
const field = (name: RegExp) => screen.getByRole("textbox", { name });
const combo = (name: RegExp) => screen.getByRole("combobox", { name });
const closed = () => waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());

beforeEach(() => {
  open.mockReset();
  permissions = [
    "crm.accounts.manage",
    "crm.leads.manage",
    "crm.opportunities.manage",
    "crm.opportunities.view_all",
    "crm.activities.manage",
    "crm.tickets.manage",
  ];
});

it("lists accounts by view and adds one owned by the user", async () => {
  answers({ ...lists, [`POST ${crm}/accounts`]: { ...clinic, id: "a9", name: "Upendo" } });
  const user = userEvent.setup();
  show(<CrmAccountsScreen />);
  await inRow("Lakeside Hotel");
  await user.selectOptions(combo(/Show/), "Not a customer yet");
  expect(screen.queryByRole("button", { name: "Lakeside Hotel" })).toBeNull();
  await inRow("Baraka Clinics");
  await user.click(button("New account"));
  await user.type(field(/^Name/), " Upendo ");
  await user.type(field(/^Customer in the ledger/), "c9"); // may not see the ledger's customers: types the code
  await user.click(button("Save account"));
  await closed();
  expect(sent(`POST ${crm}/accounts`)).toEqual({
    name: "Upendo",
    industry: null,
    email: null,
    phone: null,
    website: null,
    owner: "ann",
    customerCode: "C9",
  });
  expect(open).toHaveBeenCalledWith("/crm/accounts/a9");
});

it("shows an account with what hangs on it, and changes a contact", async () => {
  answers({
    ...lists,
    [`GET ${crm}/accounts/x1`]: hotel,
    [`PUT ${crm}/contacts/p1`]: { fullName: "Mary A." },
  });
  const user = userEvent.setup();
  show(<CrmAccountScreen />);
  await user.click(await inRow("Mary Akinyi"));
  await user.clear(field(/^Name/));
  await user.type(field(/^Name/), "Mary A.");
  await user.click(button("Save contact"));
  await closed();
  expect(sent(`PUT ${crm}/contacts/p1`)).toEqual({
    fullName: "Mary A.",
    jobTitle: "Manager",
    email: null,
    phone: null,
  });
  await user.click(screen.getByRole("tab", { name: "Tickets" }));
  await inRow("Printer offline");
  await user.click(screen.getByRole("tab", { name: "Activities" }));
  await user.click(await screen.findByRole("button", { name: "New activity" }));
  expect(screen.queryByRole("combobox", { name: /^About/ })).toBeNull(); // it is about this account
  expect(calls()).toContain(`GET ${crm}/activities?accountId=x1`);
});

it("converts a lead into the account of the same name, with an opportunity", async () => {
  answers({
    ...lists,
    [`GET ${crm}/leads/x1`]: lead,
    [`POST ${crm}/leads/x1/convert`]: { ...lead, status: "Converted", accountId: "a2", opportunityId: "o9" },
  });
  const user = userEvent.setup();
  show(<LeadScreen />);
  await user.click(await screen.findByRole("button", { name: "Convert" }));
  await waitFor(() => expect(combo(/^Account/)).toHaveTextContent("Baraka Clinics"));
  await user.type(field(/^Title/), "Ward beds");
  await user.click(inDialog("Convert"));
  await closed();
  expect(sent(`POST ${crm}/leads/x1/convert`)).toEqual({
    accountId: "a2",
    opportunityTitle: "Ward beds",
    amount: 350000,
    currencyCode: "KES",
    expectedClose: null,
  });
  expect(open).toHaveBeenCalledWith("/crm/opportunities/o9");
});

it("converts a lead into an account only", async () => {
  answers({
    ...lists,
    [`GET ${crm}/leads/x1`]: { ...lead, company: null },
    [`POST ${crm}/leads/x1/convert`]: { ...lead, status: "Converted", accountId: "a9" },
  });
  const user = userEvent.setup();
  show(<LeadScreen />);
  await user.click(await screen.findByRole("button", { name: "Convert" }));
  expect(screen.getByText("Makes a new account: Joyce Muthoni.")).toBeInTheDocument();
  await user.click(screen.getByRole("checkbox", { name: "Also start an opportunity" }));
  await waitFor(() => expect(inDialog("Convert")).toBeEnabled());
  await user.click(inDialog("Convert"));
  await closed();
  expect(sent(`POST ${crm}/leads/x1/convert`)).toEqual({ accountId: null });
  expect(open).toHaveBeenCalledWith("/crm/accounts/a9");
});

it("offers nothing to change on a closed lead", async () => {
  answers({
    ...lists,
    [`GET ${crm}/leads/x1`]: { ...lead, status: "Disqualified", disqualifyReason: "No budget" },
  });
  show(<LeadScreen />);
  expect(await screen.findByText("No budget")).toBeInTheDocument();
  for (const name of ["Edit", "Qualify", "Disqualify", "Convert"])
    expect(screen.queryByRole("button", { name })).toBeNull();
});

it("lists opportunities by view; the owner's name counts in any case", async () => {
  answers(lists);
  const user = userEvent.setup();
  show(<OpportunitiesScreen />);
  await inRow("Stock control");
  expect(screen.queryByRole("button", { name: "Training" })).toBeNull();
  await user.selectOptions(combo(/Show/), "Mine, open");
  expect(screen.queryByRole("button", { name: "Stock control" })).toBeNull();
  expect(screen.getAllByText("Late").length).toBeGreaterThan(0);
  await user.selectOptions(combo(/Show/), "Won");
  await user.click(await inRow("Training"));
  expect(open).toHaveBeenCalledWith("/crm/opportunities/o3");
});

it("adds an opportunity to a chosen account", async () => {
  answers({ ...lists, [`POST ${crm}/opportunities`]: { ...deal, id: "o9" } });
  const user = userEvent.setup();
  show(<OpportunitiesScreen />);
  await inRow("Stock control");
  await user.click(button("New opportunity"));
  expect(button("Save opportunity")).toBeDisabled();
  await pick(user, combo(/^Account/), "Baraka");
  await user.type(field(/^Title/), "Beds");
  await user.type(field(/^Amount/), "2,500");
  await user.click(button("Save opportunity"));
  await closed();
  expect(sent(`POST ${crm}/opportunities`)).toEqual({
    accountId: "a2",
    title: "Beds",
    amount: 2500,
    currencyCode: "KES",
    stage: "Prospecting",
    probability: null,
    expectedClose: null,
    owner: "ann",
  });
});

it("moves an opportunity to the following stage and closes it as lost with a reason", async () => {
  answers({
    ...lists,
    [`GET ${crm}/opportunities/x1`]: deal,
    [`POST ${crm}/opportunities/x1/stage`]: { ...deal, stage: "Negotiation" },
    [`POST ${crm}/opportunities/x1/lose`]: { ...deal, stage: "Lost" },
  });
  const user = userEvent.setup();
  show(<OpportunityScreen />);
  await user.click(await screen.findByRole("button", { name: "Change stage" }));
  await user.click(inDialog("Change stage"));
  await closed();
  expect(sent(`POST ${crm}/opportunities/x1/stage`)).toEqual({
    stage: "Negotiation",
    probability: null,
    note: null,
  });
  await user.click(button("Lost"));
  await user.type(field(/^Reason/), "Too dear");
  await user.click(inDialog("Lost"));
  await closed();
  expect(sent(`POST ${crm}/opportunities/x1/lose`)).toEqual({ reason: "Too dear" });
});

it("shows the pipeline by stage with the backend's totals, and moves from a card", async () => {
  answers({
    ...lists,
    [`GET ${crm}/opportunities/pipeline`]: [
      { stage: "Proposal", currencyCode: "KES", count: 2, amount: 2000, weightedAmount: 1000 },
    ],
    [`POST ${crm}/opportunities/x1/win`]: { ...deal, stage: "Won" },
  });
  const user = userEvent.setup();
  show(<PipelineScreen />);
  const proposal = within(await screen.findByRole("region", { name: "Proposal" }));
  expect(await proposal.findByText("2,000.00 KES")).toBeInTheDocument();
  expect(proposal.getAllByRole("listitem")).toHaveLength(2);
  expect(screen.queryByText("Training")).toBeNull(); // won
  await user.click(screen.getByRole("checkbox", { name: "Only mine" }));
  expect(proposal.getAllByRole("listitem")).toHaveLength(1);
  expect(proposal.queryByText("2,000.00 KES")).toBeNull();
  await user.click(button("Move Booking system"));
  await user.click(await screen.findByRole("menuitem", { name: "Move to Won" }));
  await user.click(inDialog("Won"));
  await closed();
  expect(sent(`POST ${crm}/opportunities/x1/win`)).toEqual({ note: null });
});

it("starts with the user's own work, marks it done, and adds an activity to a lead", async () => {
  answers({
    ...lists,
    [`POST ${crm}/activities/c1/complete`]: { ...call, doneOn: today() },
    [`POST ${crm}/activities`]: call,
  });
  const user = userEvent.setup();
  show(<ActivitiesScreen />);
  const done = await inRow("Done");
  expect(screen.queryByText("Board decides")).toBeNull();
  expect(screen.getAllByRole("link", { name: "Booking system" })[0]).toHaveAttribute(
    "href",
    "/crm/opportunities/x1",
  );
  await user.click(done);
  await user.type(field(/^What came of it/), "Three");
  await user.click(inDialog("Done"));
  await closed();
  expect(sent(`POST ${crm}/activities/c1/complete`)).toEqual({ doneOn: today(), outcome: "Three" });

  await user.click(button("New activity"));
  await pick(user, combo(/^About/), "Joyce");
  await user.selectOptions(combo(/^Kind/), "Note");
  expect(screen.queryByLabelText(/^Due/)).toBeNull();
  await user.type(field(/^Subject/), "Met at the fair");
  await user.click(button("Save activity"));
  await closed();
  expect(sent(`POST ${crm}/activities`)).toEqual({
    kind: "Note",
    subject: "Met at the fair",
    notes: null,
    dueOn: null,
    assignedTo: null,
    leadId: "x1",
  });
});

it("opens a ticket for a contact of the chosen account", async () => {
  answers({ ...lists, [`POST ${crm}/tickets`]: { ...ticket, id: "t9" } });
  const user = userEvent.setup();
  show(<TicketsScreen />);
  await inRow("Printer offline");
  expect(screen.queryByRole("button", { name: "Old one" })).toBeNull();
  await user.click(button("New ticket"));
  expect(screen.queryByRole("combobox", { name: /^Contact/ })).toBeNull();
  await pick(user, combo(/^Account/), "Lakeside");
  await screen.findByRole("combobox", { name: /^Contact/ });
  await pick(user, combo(/^Contact/), "Mary");
  await user.type(field(/^Subject/), "No light");
  await user.selectOptions(combo(/^Priority/), "Urgent");
  await user.click(button("Open ticket"));
  await closed();
  expect(sent(`POST ${crm}/tickets`)).toEqual({
    accountId: "x1",
    contactId: "p1",
    subject: "No light",
    description: null,
    category: null,
    priority: "Urgent",
    assignedTo: null,
  });
});

it("comments on a ticket, for staff only unless said otherwise, and resolves it", async () => {
  answers({
    ...lists,
    [`GET ${crm}/tickets/x1`]: ticket,
    [`POST ${crm}/tickets/x1/comments`]: ticket,
    [`POST ${crm}/tickets/x1/resolve`]: { ...ticket, status: "Resolved" },
  });
  const user = userEvent.setup();
  show(<TicketScreen />);
  expect(await screen.findByText("Asked for the model")).toBeInTheDocument();
  expect(screen.getByText("Staff only")).toBeInTheDocument();
  await user.type(field(/^New comment/), "On our way");
  await user.click(screen.getByRole("checkbox"));
  await user.click(button("Add comment"));
  await waitFor(() => expect(field(/^New comment/)).toHaveValue(""));
  expect(sent(`POST ${crm}/tickets/x1/comments`)).toEqual({ body: "On our way", isInternal: false });
  await user.click(button("Resolve"));
  fireEvent.change(field(/^What solved it/), { target: { value: "New cable" } });
  await user.click(inDialog("Resolve"));
  await closed();
  expect(sent(`POST ${crm}/tickets/x1/resolve`)).toEqual({ resolution: "New cable" });
});

it("only reads for someone who may not change", async () => {
  permissions = [];
  answers({ ...lists, [`GET ${crm}/tickets/x1`]: ticket });
  show(<TicketScreen />);
  expect(await screen.findByText("Asked for the model")).toBeInTheDocument();
  expect(screen.queryAllByRole("button")).toHaveLength(0);
});
