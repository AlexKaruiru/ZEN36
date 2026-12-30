// @vitest-environment jsdom
import "@testing-library/jest-dom/vitest";
import { cleanup, render, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, beforeEach, expect, it, vi } from "vitest";
import type { ModuleEntitlement } from "@/lib/api/types";
import { finds } from "@/lib/finds";
import { menuCookies, readMenuPrefs } from "@/lib/menu-prefs";
import { screens } from "@/lib/screens";
import { WorkspaceProvider } from "../workspace/workspace";
import { MenuProvider } from "./menu-state";
import { Sidebar } from "./navigation";
import { ScreenSearchProvider } from "./screen-search";

vi.mock("next/navigation", () => ({
  usePathname: () => window.location.pathname,
  useRouter: () => ({ refresh: () => {} }),
}));

const allPermissions = screens.flatMap((s) => s.needs ?? []);
const everything = ["fin", "hr", "core"].map((code) => ({ code, name: code }));
const cookie = (name: string) =>
  decodeURIComponent(document.cookie.match(new RegExp(`(?:^|; )${name}=([^;]*)`))?.[1] ?? "") || undefined;

/** Reads the cookies like the server does, so showing it twice is a reload. */
const show = (
  path = "/ledger/accounts",
  modules: ModuleEntitlement[] = everything,
  permissions = allPermissions,
) => {
  window.history.replaceState(null, "", path);
  return render(
    <WorkspaceProvider userName="ann" loaded={{ modules, permissions }}>
      <MenuProvider prefs={readMenuPrefs("ann", cookie)}>
        <ScreenSearchProvider>
          <Sidebar />
          <input aria-label="note" />
        </ScreenSearchProvider>
      </MenuProvider>
    </WorkspaceProvider>,
  );
};

beforeEach(() => {
  // biome-ignore lint/suspicious/noDocumentCookie: a clean start
  for (const name of Object.values(menuCookies("ann"))) document.cookie = `${name}=; path=/; max-age=0`;
  window.matchMedia = vi.fn(() => ({ matches: true })) as never;
  Element.prototype.scrollIntoView = vi.fn();
  Element.prototype.hasPointerCapture = vi.fn(() => false);
  globalThis.ResizeObserver = class {
    observe() {}
    unobserve() {}
    disconnect() {}
  } as never;
});
afterEach(cleanup);

it("opens where the user is, keeps other modules open, and folds sections", async () => {
  const user = userEvent.setup();
  show();
  expect(screen.getByRole("link", { name: "Chart of accounts" })).toHaveAttribute("aria-current", "page");
  expect(screen.queryByRole("link", { name: /Supplier bills/ })).toBeNull(); // a big module starts folded
  expect(screen.queryByRole("button", { name: "Procurement" })).toBeNull(); // not licensed

  await user.click(screen.getByRole("button", { name: "Payables" }));
  expect(screen.getByRole("link", { name: /Supplier bills/ })).toBeVisible();
  await user.click(screen.getByRole("button", { name: "HR and payroll" }));
  expect(screen.getByRole("link", { name: /Employees/ })).toBeVisible();
  expect(screen.getByRole("button", { name: "Finance" })).toHaveAttribute("aria-expanded", "true");

  await user.click(screen.getByRole("button", { name: "General ledger" }));
  expect(screen.queryByRole("link", { name: "Chart of accounts" })).toBeNull();

  cleanup();
  show("/"); // a reload, on another screen: as it was left
  expect(screen.getByRole("link", { name: /Supplier bills/ })).toBeVisible();
  expect(screen.queryByRole("link", { name: "Chart of accounts" })).toBeNull();
  await user.click(screen.getByRole("button", { name: "Fold all" }));
  expect(screen.queryByRole("link", { name: /Supplier bills/ })).toBeNull();
  expect(screen.queryByRole("link", { name: /Employees/ })).toBeNull();
});

it("pins favourites, keeps them, and hides those the client no longer has", async () => {
  const user = userEvent.setup();
  const favourites = () =>
    within(screen.getByRole("list", { name: "Favourites" }))
      .getAllByRole("link")
      .map((l) => l.textContent);
  show();
  expect(screen.queryByText("Favourites")).toBeNull();
  await user.click(screen.getByRole("button", { name: "Add Post a journal to favourites" }));
  await user.click(screen.getByRole("button", { name: "HR and payroll" }));
  await user.click(screen.getByRole("button", { name: "Add Employees to favourites" }));
  expect(favourites()).toEqual(["Post a journal", "Employees"]);

  cleanup();
  show("/", [{ code: "fin", name: "Finance" }]); // HR was taken away
  expect(favourites()).toEqual(["Post a journal"]);
  await user.click(
    screen.getAllByRole("button", { name: "Remove Post a journal from favourites" })[0] as HTMLElement,
  );
  expect(screen.queryByText("Favourites")).toBeNull();
});

it("marks what is not built yet", () => {
  const planned = screens.find((s) => s.planned && s.menu && s.module);
  if (!planned?.module) return; // all built: nothing to mark any more
  show(planned.path, [{ code: planned.module, name: planned.module }]);
  expect(screen.getAllByRole("link", { name: /, not built yet$/ })[0]).toBeVisible();
});

it("groups the modules only when there are many", () => {
  show();
  expect(screen.queryByText("Operations")).toBeNull();
  cleanup();
  show(
    "/",
    ["edu", "fin", "fa", "inv", "proc", "hr", "core"].map((code) => ({ code, name: code })),
  );
  const at = (text: string) => (screen.getByRole("navigation").textContent ?? "").indexOf(text);
  expect(["Industry", "School", "Money", "Finance", "Fixed assets", "Operations"].map(at)).toEqual(
    ["Industry", "School", "Money", "Finance", "Fixed assets", "Operations"]
      .map(at)
      .toSorted((a, b) => a - b),
  );
  expect(at("Industry")).toBeGreaterThan(-1);
});

it("collapses to icons with Ctrl+B and remembers it, but not while typing", async () => {
  const user = userEvent.setup();
  show();
  await user.type(screen.getByLabelText("note"), "{Control>}b{/Control}");
  expect(screen.getByRole("button", { name: "Collapse menu" })).toBeVisible();
  (document.activeElement as HTMLElement).blur();
  await user.keyboard("{Control>}b{/Control}");
  expect(screen.getByRole("button", { name: "Expand menu" })).toBeVisible();
  expect(document.cookie).toContain("zen36-menu-ann=collapsed");
});

it("opens a module's submenu beside its icon", async () => {
  const user = userEvent.setup();
  // biome-ignore lint/suspicious/noDocumentCookie: what the last visit left
  document.cookie = "zen36-menu-ann=collapsed; path=/";
  show();
  await user.click(screen.getByRole("button", { name: "Finance" }));
  const menu = await screen.findByRole("menu");
  expect(within(menu).getByText("Receivables")).toBeVisible();
  await user.click(within(menu).getByRole("menuitem", { name: /Post a journal/ }));
  expect(window.location.pathname).toBe("/ledger/journals/new");
});

it("finds a screen with Ctrl+K, also by another name for it", async () => {
  const user = userEvent.setup();
  show();
  await user.keyboard("{Control>}k{/Control}");
  await user.type(await screen.findByRole("combobox"), "coa");
  await waitFor(() => expect(screen.getAllByRole("option")).toHaveLength(1));
  await user.keyboard("{Enter}");
  expect(window.location.pathname).toBe("/ledger/accounts");
  expect(screen.queryByRole("dialog")).toBeNull();
});

it("matches every word typed, best at the start of a name", () => {
  expect(finds("Payroll runs HR and payroll", "hr runs")).toBeGreaterThan(0);
  expect(finds("Payroll runs HR and payroll", "hr bills")).toBe(0);
  expect(finds("Bank accounts", "bank")).toBeGreaterThan(finds("Chart of bank accounts", "bank"));
});

it("follows the client's set-up: module order, and only its entries, in the menu and in the search", async () => {
  const user = userEvent.setup();
  show("/ledger/accounts", [
    { code: "hr", name: "HR" },
    { code: "fin", name: "Finance", screens: ["/ledger/journals/new", "/ledger/accounts"] },
  ]);
  const names = screen.getAllByRole("button", { expanded: undefined }).map((b) => b.textContent);
  expect(names.indexOf("HR and payroll")).toBeLessThan(names.indexOf("Finance"));
  const nav = screen.getByRole("navigation");
  expect(
    within(nav)
      .getAllByRole("link")
      .map((l) => l.textContent),
  ).toEqual(["Home", "Post a journal", "Chart of accounts"]);
  await user.keyboard("{Control>}k{/Control}");
  await user.type(await screen.findByRole("combobox"), "finance");
  // The import belongs to the chart of accounts, which this client has; nothing else of Finance is found.
  await waitFor(() =>
    expect(
      screen
        .getAllByRole("option")
        .map((o) => o.textContent?.replace(/Finance$/, ""))
        .sort(),
    ).toEqual(["Chart of accounts", "Import accounts", "Post a journal"]),
  );
});

it("leaves out cookie values that make no sense", () =>
  expect(
    readMenuPrefs("ann", (name) =>
      new Map([
        ["zen36-open-ann", "+fin,x,-hr,+<b>"],
        ["zen36-pinned-ann", "/ledger/accounts,/gone,//evil,/ledger/accounts"],
      ]).get(name),
    ),
  ).toEqual({ collapsed: false, open: { fin: true, hr: false }, favourites: ["/ledger/accounts"] }));

it("shows only what the user's role allows", async () => {
  const user = userEvent.setup();
  show("/ledger/accounts", everything, ["fin.accounts.view", "fin.ar.view"]);
  const nav = screen.getByRole("navigation");
  expect(
    within(nav)
      .getAllByRole("button")
      .map((b) => b.textContent),
  ).toEqual(expect.arrayContaining(["Finance", "General ledger", "Receivables"]));
  for (const hidden of ["Payables", "HR and payroll", "Administration", "Post a journal"]) {
    expect(within(nav).queryByText(hidden)).toBeNull();
  }
  await user.keyboard("{Control>}k{/Control}");
  await user.type(await screen.findByRole("combobox"), "post a journal");
  expect(await screen.findByText("No screen matches.")).toBeVisible();
});
