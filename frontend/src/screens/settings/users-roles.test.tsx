// @vitest-environment jsdom
import { screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import type { ReactNode } from "react";
import { beforeEach, expect, it, vi } from "vitest";
import { fakeBackend, show } from "@/test/harness";
import RoleScreen from "./roles/role";
import NewRoleScreen from "./roles/role-new";
import UserScreen from "./users/user";
import UsersScreen from "./users/users";

const open = vi.fn();
let permissions: string[] = [];
let params: Record<string, string> = {};
const tab = { setTitle: () => {}, setUnsaved: () => {} };
vi.mock("@/components/workspace/workspace", () => ({
  useWorkspace: () => ({ open, userName: "ann" }),
  useScreenTab: () => ({ ...tab, params }),
  useCan: (p: string) => permissions.includes(p),
  ScreenLink: (props: { href: string; children: ReactNode }) => <a {...props}>{props.children}</a>,
}));
const { answers, calls, sent } = fakeBackend();
beforeEach(() => {
  open.mockReset();
  permissions = ["core.roles.view", "core.users.view"];
  params = {};
});

const I = "/api/v1/iam";
const decided = { verifiedBy: "bob", verifiedAt: "2026-12-01T08:00:00Z", verifierRemarks: null };
const role = (id: string, code: string, name: string, has: string[]) => ({
  id,
  code,
  name,
  activatedAt: "2026-12-01T08:00:00Z",
  permissions: has,
  proposedPermissions: [] as string[],
  status: "Approved",
  createdBy: "ann",
  changedBy: "bob",
  ...decided,
});
const clerk = role("r1", "CLERK", "Clerk", ["fin.ar.view", "fin.ar.edit"]);
const store = role("r2", "STORE", "Storekeeper", ["inv.stock.view"]);
const draft = { ...role("r3", "NEW", "Not approved", []), activatedAt: null, status: "Pending" };
const jane = {
  id: "u1",
  userName: "jane",
  email: "jane@example.test",
  displayName: "Jane W",
  isDisabled: false,
  isLocked: false,
  lockReason: null,
  passwordNeverExpires: false,
  lastLoginAt: null,
  activatedAt: "2026-12-01T08:00:00Z",
  roles: ["CLERK"],
  proposedRoles: [] as string[],
  status: "Approved",
  createdBy: "ann",
  changedBy: "bob",
  ...decided,
};
const all = { [`GET ${I}/roles`]: [clerk, store, draft], [`GET ${I}/users`]: [jane] };

it("adds a user with a made-up password, choosing among approved roles only", async () => {
  const user = userEvent.setup();
  permissions.push("core.users.manage");
  answers({ ...all, [`POST ${I}/users`]: { ...jane, id: "u2", status: "Pending" } });
  show(<UsersScreen />);
  await user.click(await screen.findByRole("button", { name: "New user" }));
  const dialog = within(screen.getByRole("dialog"));
  await user.type(dialog.getByLabelText(/^Full name/), "John K");
  await user.type(dialog.getByLabelText(/^User name/), "John.K");
  await user.type(dialog.getByLabelText(/^Email/), "john@example.test");
  await user.click(dialog.getByRole("button", { name: "Make one up" }));
  expect(dialog.getByRole("button", { name: "Save user" })).toBeDisabled(); // no role yet
  await user.click(await dialog.findByRole("checkbox", { name: "Clerk" }));
  expect(dialog.queryByRole("checkbox", { name: "Not approved" })).toBeNull();
  await user.click(dialog.getByRole("button", { name: "Save user" }));
  await waitFor(() => expect(open).toHaveBeenCalledWith("/settings/users/u2"));
  expect(sent(`POST ${I}/users`)).toEqual({
    displayName: "John K",
    userName: "john.k",
    email: "john@example.test",
    roleCodes: ["CLERK"],
    initialPassword: expect.stringMatching(/^\S{14}$/),
  });
});

it("shows what a waiting change adds and removes, and lets another person approve it", async () => {
  const user = userEvent.setup();
  permissions.push("core.users.approve");
  params = { id: "u1" };
  const waiting = {
    ...jane,
    status: "Pending",
    proposedRoles: ["STORE"],
    verifiedBy: null,
    verifiedAt: null,
  };
  answers({
    ...all,
    [`GET ${I}/users/u1`]: { ...waiting, changedBy: "carl" },
    [`POST ${I}/users/u1/approve`]: jane,
  });
  show(<UserScreen />);
  expect(await screen.findByText("Added:")).toBeInTheDocument();
  expect((await screen.findByText("Clerk")).tagName).toBe("S");
  expect(screen.getByText("Change waiting")).toBeVisible();
  // Ann created the account but did not ask for this change, so she may approve it.
  await user.click(screen.getByRole("button", { name: "Approve" }));
  await user.click(within(screen.getByRole("dialog")).getByRole("button", { name: "Approve" }));
  await waitFor(() => expect(calls()).toContain(`POST ${I}/users/u1/approve`));
});

it("does not offer approval to whoever asked for the change", async () => {
  permissions.push("core.users.approve");
  params = { id: "u1" };
  answers({
    ...all,
    [`GET ${I}/users/u1`]: { ...jane, status: "Pending", proposedRoles: ["STORE"], changedBy: "ann" },
  });
  show(<UserScreen />);
  expect(await screen.findByText(/someone else must approve/)).toBeVisible();
  expect(screen.queryByRole("button", { name: "Approve" })).toBeNull();
});

it("leaves your own account to someone else", async () => {
  permissions.push("core.users.approve", "core.users.manage");
  params = { id: "u1" };
  answers({
    ...all,
    [`GET ${I}/users/u1`]: {
      ...jane,
      userName: "Ann",
      status: "Pending",
      proposedRoles: ["STORE"],
      changedBy: "bob",
    },
  });
  show(<UserScreen />);
  expect(await screen.findByText(/This is your own account/)).toBeVisible();
  expect(screen.queryByRole("button", { name: "Account" })).toBeNull();
  expect(screen.queryByRole("button", { name: "Approve" })).toBeNull();
});

it("locks an account with a reason", async () => {
  const user = userEvent.setup();
  permissions.push("core.users.manage");
  params = { id: "u1" };
  answers({
    ...all,
    [`GET ${I}/users/u1`]: jane,
    [`POST ${I}/users/u1/lock`]: { ...jane, isLocked: true, lockReason: "Phone stolen" },
  });
  show(<UserScreen />);
  await user.click(await screen.findByRole("button", { name: "Account" }));
  expect(screen.queryByRole("menuitem", { name: /Never expire/ })).toBeNull(); // needs the approve right
  await user.click(screen.getByRole("menuitem", { name: "Lock" }));
  const dialog = within(await screen.findByRole("dialog"));
  await user.type(dialog.getByRole("textbox"), "Phone stolen");
  await user.click(dialog.getByRole("button", { name: "Lock" }));
  await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
  expect(sent(`POST ${I}/users/u1/lock`)).toEqual({ reason: "Phone stolen" });
});

const available = ["fin.ar.approve", "fin.ar.edit", "fin.ar.view", "inv.stock.view"].map((permission) => ({
  module: permission.split(".")[0],
  permission,
}));

it("builds a role from ticks, with View coming along", async () => {
  const user = userEvent.setup();
  answers({ [`GET ${I}/permissions`]: available, [`POST ${I}/roles`]: { ...clerk, status: "Pending" } });
  show(<NewRoleScreen />);
  await user.type(await screen.findByLabelText(/^Name/), "Clerk");
  await user.type(screen.getByLabelText(/^Code/), "clerk");
  expect(screen.getByRole("button", { name: "Save role" })).toBeDisabled();
  for (const part of document.querySelectorAll("details")) part.open = true; // jsdom does not do it on a click
  const tick = (name: RegExp) => screen.getByRole("checkbox", { name });
  await user.click(tick(/^Receivables:\s*Add and change/));
  expect(tick(/^Receivables:\s*View/)).toBeChecked();
  expect(tick(/^All of Finance/)).toHaveAttribute("aria-checked", "mixed");
  await user.click(tick(/^All of Inventory/));
  await user.click(screen.getByRole("button", { name: "Save role" }));
  await waitFor(() => expect(open).toHaveBeenCalledWith("/settings/roles/r1"));
  const body = sent(`POST ${I}/roles`);
  expect(body).toMatchObject({ code: "CLERK", name: "Clerk" });
  expect(body.permissions.sort()).toEqual(["fin.ar.edit", "fin.ar.view", "inv.stock.view"]);
});

it("changes a role, dropping permissions of a module that is gone", async () => {
  const user = userEvent.setup();
  permissions.push("core.roles.manage");
  params = { id: "r1" };
  const old = { ...clerk, permissions: [...clerk.permissions, "pos.view"] };
  const changed = { ...old, status: "Pending", proposedPermissions: ["*"], changedBy: "ann" };
  answers({
    ...all,
    [`GET ${I}/permissions`]: available,
    [`GET ${I}/roles/r1`]: () => (calls().some((c) => c.startsWith("POST")) ? changed : old),
    [`POST ${I}/roles/r1/permissions`]: changed,
  });
  show(<RoleScreen />);
  expect(await screen.findByRole("link", { name: "Jane W" })).toHaveAttribute("href", "/settings/users/u1");
  await user.click(screen.getByRole("button", { name: "Edit" }));
  expect(await screen.findByText(/1 permissions are of modules you no longer have/)).toBeVisible();
  await user.click(screen.getByRole("switch"));
  await user.click(screen.getByRole("button", { name: "Save role" }));
  await waitFor(() => expect(sent(`POST ${I}/roles/r1/permissions`)).toEqual({ permissions: ["*"] }));
  expect(await screen.findByText(/someone else must approve/)).toBeVisible();
});
