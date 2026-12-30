// @vitest-environment jsdom
import { screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import type { ReactNode } from "react";
import { beforeEach, expect, it, vi } from "vitest";
import { fakeBackend, show } from "@/test/harness";
import OrganisationScreen from "./organisation";
import SecurityEventsScreen from "./security-events";
import { UserScopeSection } from "./users/user-scope";

let permissions: string[] = [];
let branches = true;
vi.mock("@/components/workspace/workspace", () => ({
  useWorkspace: () => ({ userName: "ann", access: { branches } }),
  useCan: (p: string) => permissions.includes(p),
  ScreenLink: (props: { href: string; children: ReactNode }) => <a {...props}>{props.children}</a>,
}));
const refresh = vi.fn();
vi.mock("next/navigation", () => ({ useRouter: () => ({ refresh }) }));
vi.mock("@/lib/picture", () => ({
  shrinkPicture: async (file: File) => {
    if (file.type !== "image/png") throw new Error("no picture");
    return "data:image/png;base64,small";
  },
}));
const { answers, calls, sent } = fakeBackend();
beforeEach(() => {
  permissions = ["core.org.view", "core.org.manage", "core.users.view"];
  branches = true;
});

const I = "/api/v1/iam";
const unit = (code: string, name: string, kind: string, parentCode: string | null, isActive = true) => ({
  id: code.toLowerCase(),
  code,
  name,
  kind,
  parentCode,
  isActive,
  createdBy: "bob",
  createdAt: "2026-12-01T08:00:00Z",
});
const units = [
  unit("HQ", "Zen Ltd", "Company", null),
  unit("NRB", "Nairobi", "Branch", "HQ"),
  unit("FIN", "Finance", "Department", "NRB"),
  unit("MSA", "Mombasa", "Branch", "HQ", false),
];
const act = async (user: ReturnType<typeof userEvent.setup>, name: string, item: string) => {
  await user.click(await screen.findByRole("button", { name: `Actions for ${name}` }));
  await user.click(await screen.findByRole("menuitem", { name: item }));
};

it("starts with the company", async () => {
  const user = userEvent.setup();
  answers({ [`GET ${I}/org-units`]: [], [`POST ${I}/org-units`]: units[0] });
  show(<OrganisationScreen />);
  await user.click(await screen.findByRole("button", { name: "Add the company" }));
  const dialog = within(screen.getByRole("dialog"));
  expect(dialog.queryByLabelText(/^What it is/)).toBeNull();
  await user.type(dialog.getByLabelText(/^Name/), "Zen Ltd");
  await user.type(dialog.getByLabelText(/^Code/), "hq");
  await user.click(dialog.getByRole("button", { name: "Add" }));
  await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
  expect(sent(`POST ${I}/org-units`)).toEqual({
    code: "HQ",
    name: "Zen Ltd",
    kind: "Company",
    parentCode: null,
  });
});

it("shows units under each other and offers branches only under the company, for clients that have them", async () => {
  const user = userEvent.setup();
  answers({ [`GET ${I}/org-units`]: units });
  const { unmount } = show(<OrganisationScreen />);
  const nairobi = (await screen.findByText("Nairobi")).closest("li") as HTMLElement;
  expect(within(nairobi).getByText("Finance")).toBeVisible();
  expect(within(nairobi).queryByText("Mombasa")).toBeNull();
  const kinds = async (name: string) => {
    await act(user, name, "Add under it");
    const found = within(screen.getByRole("dialog"))
      .queryAllByRole("option")
      .map((o) => o.textContent);
    await user.click(screen.getByRole("button", { name: "Cancel" }));
    return found;
  };
  expect(await kinds("Zen Ltd")).toEqual(["Branch", "Department"]);
  expect(await kinds("Nairobi")).toEqual([]); // only a department: nothing to choose
  unmount();
  branches = false;
  show(<OrganisationScreen />);
  expect(await kinds("Zen Ltd")).toEqual([]);
});

it("switches a unit on again, and shows why one cannot be switched off", async () => {
  const user = userEvent.setup();
  answers({
    [`GET ${I}/org-units`]: units,
    [`POST ${I}/org-units/msa/active`]: { ...units[3], isActive: true },
  });
  show(<OrganisationScreen />);
  await act(user, "Mombasa", "Activate");
  await user.click(within(screen.getByRole("dialog")).getByRole("button", { name: "Activate" }));
  await waitFor(() => expect(sent(`POST ${I}/org-units/msa/active`)).toEqual({ isActive: true }));
  await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
  await user.click(await screen.findByRole("button", { name: "Actions for Mombasa" }));
  expect(screen.queryByRole("menuitem", { name: "Add under it" })).toBeNull(); // still off in this list
});

const jane = { id: "u1", userName: "jane", displayName: "Jane W" } as never;

it("limits a user to a branch, which brings its departments along", async () => {
  const user = userEvent.setup();
  const scope = { userId: "u1", userName: "jane", assigned: [] as string[], effective: null };
  answers({
    [`GET ${I}/org-units`]: units,
    [`GET ${I}/users/u1/scope`]: scope,
    [`POST ${I}/users/u1/scope`]: { ...scope, assigned: ["NRB"], effective: ["FIN", "NRB"] },
  });
  show(<UserScopeSection user={jane} canChange />);
  expect(await screen.findByText("Every branch and department")).toBeVisible();
  await user.click(await screen.findByRole("button", { name: "Change" }));
  const dialog = within(screen.getByRole("dialog"));
  await user.click(dialog.getByRole("switch", { name: "Every branch and department" }));
  expect(dialog.getByRole("button", { name: "Save" })).toBeDisabled(); // none would mean every one
  await user.click(await dialog.findByRole("checkbox", { name: "Nairobi" }));
  expect(dialog.getByRole("checkbox", { name: "Finance" })).toBeChecked();
  expect(dialog.getByRole("checkbox", { name: "Finance" })).toBeDisabled();
  expect(dialog.queryByRole("checkbox", { name: "Mombasa" })).toBeNull(); // switched off
  await user.click(dialog.getByRole("button", { name: "Save" }));
  await waitFor(() => expect(sent(`POST ${I}/users/u1/scope`)).toEqual({ unitCodes: ["NRB"] }));
});

it("asks for a period of security events and narrows them to what was refused", async () => {
  const user = userEvent.setup();
  const event = (kind: string, userName: string, userId: string | null) => ({
    kind,
    userId,
    userName,
    actor: null,
    ip: "10.0.0.7",
    detail: null,
    at: "2026-12-23T08:00:00Z",
  });
  answers({
    [`GET ${I}/security-events`]: [
      event("LoginSucceeded", "jane", "u1"),
      event("LoginFailed", "stranger", null),
    ],
  });
  show(<SecurityEventsScreen />);
  const table = within(await screen.findByRole("table")); // the cards for phones say the same again
  expect(table.getByRole("link", { name: "jane" })).toHaveAttribute("href", "/settings/users/u1");
  expect(screen.queryByRole("link", { name: "stranger" })).toBeNull(); // nobody by that name
  const asked = calls().find((c) => c.includes("security-events")) ?? "";
  expect(asked).toMatch(/from=.*to=.*take=1000/);
  await user.selectOptions(screen.getByRole("combobox", { name: "What" }), "Refused and locked");
  expect(screen.queryByText("jane")).toBeNull();
  expect(within(screen.getByRole("table")).getByText("stranger")).toBeVisible();
});

it("keeps what documents print about the company", async () => {
  const user = userEvent.setup({ applyAccept: false });
  const company = { name: "Zen Ltd", address: "Old Road", phone: null, taxPin: null, logo: null };
  answers({
    [`GET ${I}/org-units`]: units,
    [`GET ${I}/company`]: company,
    [`PUT ${I}/company`]: company,
  });
  show(<OrganisationScreen />);
  await act(user, "Zen Ltd", "Logo, colour, address and PIN");
  const address = await screen.findByRole("textbox", { name: /^Address/ });
  expect(address).toHaveValue("Old Road");
  await user.clear(address);
  await user.type(address, "12 Moi Avenue");
  await user.type(screen.getByLabelText(/^KRA PIN/), "p051234567a");
  await user.upload(screen.getByLabelText("Logo"), new File(["x"], "logo.txt", { type: "text/plain" }));
  expect(await screen.findByRole("alert")).toHaveTextContent("not a picture");
  await user.upload(screen.getByLabelText("Logo"), new File(["x"], "logo.png", { type: "image/png" }));
  expect(await screen.findByRole("img", { name: "Logo" })).toBeVisible();
  const colour = screen.getByLabelText("Colour of the screens");
  await user.selectOptions(colour, "Another colour");
  const code = screen.getByLabelText("Colour code");
  await user.clear(code);
  await user.type(code, "12ab");
  expect(screen.getByText(/^Use # and six/)).toBeVisible();
  await user.selectOptions(colour, "Pink");
  await user.click(screen.getByRole("button", { name: "Save details" }));
  await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
  expect(refresh).toHaveBeenCalled();
  expect(sent(`PUT ${I}/company`)).toEqual({
    address: "12 Moi Avenue",
    phone: "",
    paymentDetails: "",
    email: "",
    website: "",
    taxPin: "P051234567A",
    logo: "data:image/png;base64,small",
    colour: "pink",
  });
  // Only the company has them.
  await user.click(screen.getByRole("button", { name: "Actions for Nairobi" }));
  expect(screen.queryByRole("menuitem", { name: "Logo, colour, address and PIN" })).toBeNull();
});
