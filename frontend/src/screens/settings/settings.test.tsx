// @vitest-environment jsdom
import { screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { beforeEach, expect, it, vi } from "vitest";
import { fakeBackend, pick, show } from "@/test/harness";
import SettingsScreen from "./settings";

let permissions: string[] = [];
const setUnsaved = vi.fn();
const tab = { setTitle: () => {}, setUnsaved, params: {} };
vi.mock("@/components/workspace/workspace", () => ({
  useWorkspace: () => ({ open: () => {}, userName: "ann" }),
  useScreenTab: () => tab,
  useCan: (p: string) => permissions.includes(p),
}));
const { answers, sent } = fakeBackend();
beforeEach(() => {
  setUnsaved.mockReset();
  permissions = ["core.settings.view", "core.settings.edit"];
});

const url = "/api/v1/iam/settings";
const setting = (key: string, module: string, kind: string, value: string | null, more = {}) => ({
  key,
  module,
  kind,
  value,
  fileValue: value,
  isChanged: false,
  min: null,
  max: null,
  choices: [] as string[],
  required: true,
  changedBy: null,
  changedAt: null,
  waiting: null as object | null,
  ...more,
});
const change = (maker: string, newValue: string | null, status = "Pending") => ({
  id: "c1",
  key: "Iam:MaxFailedLogins",
  oldValue: "3",
  newValue,
  status,
  maker,
  createdAt: "2026-12-25T08:00:00Z",
  verifiedBy: null,
  verifiedAt: null,
  remarks: null,
});
const tries = setting("Iam:MaxFailedLogins", "core", "Number", "3", { min: 1, max: 20 });
const all = (first = tries, needsApproval = true) => ({
  settings: [
    first,
    setting("Iam:PasswordRequireDigit", "core", "Flag", "true"),
    setting("Approvals:Modules:fin:Records:ar_invoice", "fin", "Flag", "true"),
    setting("Hr:NetPayAccountCode", "hr", "Account", "2300", {
      fileValue: "2310",
      isChanged: true,
      changedBy: "bob",
      changedAt: "2026-12-20T08:00:00Z",
      choices: ["Liability"],
    }),
  ],
  needsApproval,
  accounts: [
    { code: "2300", name: "Net pay", type: "Liability" },
    { code: "2310", name: "Pay owed", type: "Liability" },
    { code: "6000", name: "Salaries", type: "Expense" },
  ],
  currencies: [],
  warehouses: [],
});

it("collects changes from every tab, shows them once more and sends them together", async () => {
  const user = userEvent.setup();
  answers({ [`GET ${url}`]: all(), [`PUT ${url}`]: all() });
  show(<SettingsScreen />);
  const box = await screen.findByLabelText("Wrong passwords before an account locks");
  await user.clear(box);
  expect(screen.getByText("A whole number from 1 to 20")).toBeInTheDocument();
  expect(screen.getByRole("button", { name: "Review and save" })).toBeDisabled();
  await user.type(box, "5");
  expect(setUnsaved).toHaveBeenLastCalledWith(true);

  await user.click(screen.getByRole("tab", { name: "Approvals" }));
  await user.click(screen.getByRole("switch", { name: "Customer invoices" }));
  await user.click(screen.getByRole("tab", { name: "Modules" }));
  expect(screen.getByText("Standard: 2310 Pay owed")).toBeInTheDocument();
  await user.click(screen.getByRole("button", { name: "Back to standard" }));

  expect(screen.getByText("3 changes not saved")).toBeInTheDocument();
  await user.click(screen.getByRole("button", { name: "Review and save" }));
  const dialog = within(screen.getByRole("dialog"));
  expect(dialog.getByText("They apply once a second person approves them.")).toBeInTheDocument();
  expect(dialog.getByText("Approval: Customer invoices")).toBeInTheDocument();
  expect(dialog.getByText("On → Off")).toBeInTheDocument();
  expect(dialog.getByText("2300 Net pay → 2310 Pay owed")).toBeInTheDocument();
  await user.click(dialog.getByRole("button", { name: "Save" }));
  await waitFor(() => expect(screen.queryByRole("dialog")).not.toBeInTheDocument());
  expect(sent(`PUT ${url}`)).toEqual({
    changes: [
      { key: "Iam:MaxFailedLogins", value: "5" },
      { key: "Approvals:Modules:fin:Records:ar_invoice", value: "false" },
      { key: "Hr:NetPayAccountCode", value: null },
    ],
  });
  expect(screen.queryByText(/not saved/)).not.toBeInTheDocument();
  expect(setUnsaved).toHaveBeenLastCalledWith(false);
});

it("offers accounts of the right type only, and typing the old value again is no change", async () => {
  const user = userEvent.setup();
  answers({ [`GET ${url}`]: all(tries, false) });
  show(<SettingsScreen />);
  await user.click(await screen.findByRole("tab", { name: "Modules" }));
  const account = screen.getByRole("combobox", { name: /Net pay account/ });
  await user.click(account);
  expect(screen.queryByText("6000 Salaries")).not.toBeInTheDocument();
  await user.keyboard("{Escape}");
  await pick(user, account, "2310");
  expect(screen.getByText("1 change not saved")).toBeInTheDocument();
  await user.click(screen.getByRole("button", { name: "Review and save" }));
  expect(within(screen.getByRole("dialog")).getByText("They apply to everyone at once.")).toBeInTheDocument();
  await user.keyboard("{Escape}");
  await pick(user, screen.getByRole("combobox", { name: /Net pay account/ }), "2300");
  expect(screen.queryByText("1 change not saved")).not.toBeInTheDocument();
});

it("shows an account that is set but no longer in use", async () => {
  const user = userEvent.setup();
  answers({ [`GET ${url}`]: { ...all(), accounts: [] } });
  show(<SettingsScreen />);
  await user.click(await screen.findByRole("tab", { name: "Modules" }));
  expect(screen.getByRole("combobox", { name: /Net pay account/ })).toHaveTextContent(
    "2300 (not found, or not in use)",
  );
});

it("lets a second person approve a waiting change, not whoever entered it", async () => {
  const user = userEvent.setup();
  permissions = ["core.settings.view", "core.settings.approve"];
  answers({
    [`GET ${url}`]: all({ ...tries, waiting: change("bob", "5") }),
    [`POST ${url}/changes/c1/approve`]: change("bob", "5", "Approved"),
  });
  show(<SettingsScreen />);
  expect(await screen.findByRole("tab", { name: "Sign-in (1)" })).toBeInTheDocument();
  expect(screen.getByText("Waiting: 5, entered by bob")).toBeInTheDocument();
  expect(screen.queryByRole("textbox")).not.toBeInTheDocument(); // may not change anything
  await user.click(screen.getByRole("button", { name: "Approve" }));
  await user.click(within(screen.getByRole("dialog")).getByRole("button", { name: "Approve" }));
  await waitFor(() => expect(screen.queryByRole("dialog")).not.toBeInTheDocument());
  expect(sent(`POST ${url}/changes/c1/approve`)).toEqual({ remarks: null });
});

it("lets whoever entered a change take it back", async () => {
  const user = userEvent.setup();
  answers({ [`GET ${url}`]: all({ ...tries, waiting: change("ann", "5") }), [`PUT ${url}`]: all() });
  show(<SettingsScreen />);
  expect(
    await screen.findByText("You entered or corrected this, so someone else must approve it."),
  ).toBeInTheDocument();
  await user.click(screen.getByRole("button", { name: "Take back" }));
  await user.click(within(screen.getByRole("dialog")).getByRole("button", { name: "Take back" }));
  await waitFor(() => expect(sent(`PUT ${url}`)).toEqual({ changes: [{ key: tries.key, value: null }] }));
});

it("lists who changed what", async () => {
  const user = userEvent.setup();
  const done = { ...change("bob", null, "Approved"), oldValue: "5", verifiedBy: "ann" };
  answers({ [`GET ${url}`]: all(), [`GET ${url}/changes`]: [done] });
  show(<SettingsScreen />);
  await user.click(await screen.findByRole("tab", { name: "Changes" }));
  const table = within(await screen.findByRole("table", { name: "Changes" }));
  expect(table.getByText("Wrong passwords before an account locks")).toBeInTheDocument();
  expect(table.getByText("Standard: 3")).toBeInTheDocument();
});
