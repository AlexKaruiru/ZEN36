// @vitest-environment jsdom
import { screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import type { ReactNode } from "react";
import { beforeEach, expect, it, vi } from "vitest";
import { fakeBackend, show } from "@/test/harness";
import ConnectedAppScreen from "./apps/app";
import NewConnectedAppScreen from "./apps/app-new";

const open = vi.fn();
let permissions: string[] = [];
const tab = { setTitle: () => {}, setUnsaved: () => {}, params: { id: "a1" } };
vi.mock("@/components/workspace/workspace", () => ({
  useWorkspace: () => ({ open, userName: "ann" }),
  useScreenTab: () => tab,
  useCan: (p: string) => permissions.includes(p),
  ScreenLink: (props: { href: string; children: ReactNode }) => <a {...props}>{props.children}</a>,
}));
const { answers, sent } = fakeBackend();
beforeEach(() => {
  open.mockReset();
  permissions = ["core.apps.view", "core.apps.manage"];
});

const A = "/api/v1/iam/apps";
const key = {
  id: "k1",
  prefix: "zen36_0123456789ab",
  createdBy: "ann",
  createdAt: "2026-12-29T08:00:00Z",
  expiresAt: "2027-12-29T08:00:00Z",
  revokedBy: null,
  revokedAt: null as string | null,
  lastUsedAt: null,
  lastAddress: null,
  works: true,
};
const shop = {
  id: "a1",
  code: "SHOP",
  name: "Web shop",
  contact: null,
  signsAs: "app:shop",
  roleCode: "SHOP",
  roleName: "Shop",
  permissions: ["fin.ar.view"],
  permissionsLeftOut: ["fin.ar.approve"],
  requestsPerMinute: 60,
  allowedAddresses: [] as string[],
  isActive: true,
  keys: [] as (typeof key)[],
  status: "Approved",
  createdBy: "ann",
  createdAt: "2026-12-29T08:00:00Z",
  verifiedBy: "bob",
  verifiedAt: "2026-12-29T09:00:00Z",
  verifierRemarks: null,
  changedBy: "ann",
};
const role = (code: string, name: string, has: string[]) => ({
  id: code,
  code,
  name,
  activatedAt: "2026-12-01T08:00:00Z",
  permissions: has,
  proposedPermissions: [],
  status: "Approved",
});

it("connects an app with one narrow role and the addresses it may call from", async () => {
  const user = userEvent.setup();
  answers({
    "GET /api/v1/iam/roles": [role("ADMIN", "Administrator", ["*"]), role("SHOP", "Shop", ["fin.ar.view"])],
    [`POST ${A}`]: { ...shop, status: "Pending" },
  });
  show(<NewConnectedAppScreen />);
  await user.type(screen.getByLabelText(/^Name/), "Web shop");
  await user.type(screen.getByLabelText(/^Code/), "shop");
  await screen.findByRole("option", { name: "Shop" });
  expect(screen.queryByRole("option", { name: "Administrator" })).toBeNull();
  await user.selectOptions(screen.getByLabelText(/^Role/), "SHOP");
  await user.type(screen.getByLabelText(/^Addresses/), "41.90.1.7{Enter}10.0.0.0/8");
  await user.click(screen.getByRole("button", { name: "Send for approval" }));
  await waitFor(() => expect(open).toHaveBeenCalledWith("/settings/apps/a1"));
  expect(sent(`POST ${A}`)).toEqual({
    code: "SHOP",
    name: "Web shop",
    contact: null,
    roleCode: "SHOP",
    requestsPerMinute: 60,
    allowedAddresses: ["41.90.1.7", "10.0.0.0/8"],
  });
});

it("shows a new key once and withdraws it", async () => {
  const user = userEvent.setup();
  let now = shop;
  answers({
    [`GET ${A}/a1/hooks`]: [],
    [`GET ${A}/a1`]: () => now,
    [`POST ${A}/a1/keys`]: () => {
      now = { ...shop, keys: [key] };
      return { key: `${key.prefix}_secret`, app: now };
    },
    [`POST ${A}/a1/keys/k1/revoke`]: () => {
      now = { ...shop, keys: [{ ...key, works: false, revokedAt: "2026-12-30T08:00:00Z" }] };
      return now;
    },
  });
  show(<ConnectedAppScreen />);
  await user.click(await screen.findByRole("button", { name: "Make a key" }));
  await user.click(within(screen.getByRole("dialog")).getByRole("button", { name: "Make a key" }));
  expect(await screen.findByText(`${key.prefix}_secret`)).toBeInTheDocument();
  expect(sent(`POST ${A}/a1/keys`)).toEqual({ validDays: 365 });
  await user.click(screen.getByRole("button", { name: "I have it" }));
  await waitFor(() => expect(screen.queryByText(`${key.prefix}_secret`)).toBeNull());

  // Each row is there twice: as a table row and, for phones, as a card.
  const [withdraw] = await screen.findAllByRole("button", { name: "Withdraw" });
  await user.click(withdraw as HTMLElement);
  await user.click(within(screen.getByRole("dialog")).getByRole("button", { name: "Withdraw" }));
  expect(await screen.findAllByText("Withdrawn")).not.toHaveLength(0);
  expect(screen.queryByRole("button", { name: "Withdraw" })).toBeNull();
});

it("makes no key before approval, and nothing at all for those who may only look", async () => {
  permissions = ["core.apps.view"];
  answers({ [`GET ${A}/a1/hooks`]: [], [`GET ${A}/a1`]: { ...shop, status: "Pending" } });
  show(<ConnectedAppScreen />);
  expect(await screen.findByText("Keys can be made after approval.")).toBeInTheDocument();
  for (const name of ["Make a key", "Edit", "Switch off"]) {
    expect(screen.queryByRole("button", { name })).toBeNull();
  }
});
