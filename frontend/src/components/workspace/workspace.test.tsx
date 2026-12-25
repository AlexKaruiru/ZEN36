// @vitest-environment jsdom
import "@testing-library/jest-dom/vitest";
import { act, cleanup, render, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { Circle } from "lucide-react";
import { createElement, lazy, useState, useSyncExternalStore } from "react";
import { afterEach, beforeEach, expect, it, vi } from "vitest";
import { Dialog } from "../ui/overlay";
import { TabBar } from "./tab-bar";
import { useScreenTab, WorkspaceProvider, WorkspaceScreens } from "./workspace";

// Next.js's part: usePathname follows pushState, replaceState and Back.
vi.mock("next/navigation", () => {
  const listeners = new Set<() => void>();
  const tell = () => {
    for (const listener of listeners) listener();
  };
  for (const name of ["pushState", "replaceState"] as const) {
    const original = window.history[name].bind(window.history);
    window.history[name] = (...args) => {
      original(...args);
      tell();
    };
  }
  window.addEventListener("popstate", tell);
  const subscribe = (listener: () => void) => {
    listeners.add(listener);
    return () => listeners.delete(listener);
  };
  return {
    usePathname: () => useSyncExternalStore(subscribe, () => window.location.pathname),
    useRouter: () => ({ refresh: () => {} }),
  };
});

/** A form whose save is refused the first time. */
function FormScreen({ name }: { name: string }) {
  const { setUnsaved, setTitle, close } = useScreenTab();
  const [saves, setSaves] = useState(0);
  return (
    <form
      onSubmit={(e) => {
        e.preventDefault();
        if (saves > 0) setUnsaved(false);
        setSaves(saves + 1);
      }}
    >
      <input aria-label={name} />
      <button type="submit">Save</button>
      <button
        type="button"
        onClick={() => {
          setUnsaved(false);
          close();
        }}
      >
        Save and close
      </button>
      <button type="button" onClick={() => setTitle("Journal 6")}>
        Name it
      </button>
      <Dialog trigger={<button type="button">Details</button>} title={`Details of ${name}`} />
    </form>
  );
}

vi.mock("@/lib/screens", async (original) => {
  const real = await original<typeof import("@/lib/screens")>();
  const make = (path: string, title: "menu.fin.accounts" | "menu.fin.journals", module?: string) => ({
    path,
    title,
    module,
    icon: Circle,
    component: lazy(async () => ({ default: () => createElement(FormScreen, { name: path }) })),
  });
  const screens = [
    { ...make("/", "menu.fin.accounts"), title: "nav.home" as const },
    make("/a", "menu.fin.accounts"),
    make("/b", "menu.fin.journals"),
    make("/hr", "menu.fin.journals", "hr"),
  ];
  return { ...real, screens, matchScreen: (path: string) => real.matchScreen(path, screens) };
});

const show = (path: string) => {
  window.history.replaceState(null, "", path);
  return render(
    <WorkspaceProvider
      userName="ann"
      loaded={{ modules: [{ code: "fin", name: "Finance" }], permissions: [] }}
    >
      <TabBar />
      <WorkspaceScreens>outside</WorkspaceScreens>
    </WorkspaceProvider>,
  );
};
const tab = (name: RegExp) => screen.findByRole("tab", { name });
const go = (path: string) => window.history.pushState(null, "", path);

beforeEach(() => {
  sessionStorage.clear();
  window.matchMedia = vi.fn(() => ({ matches: true })) as never;
  window.scrollTo = vi.fn() as never;
  Element.prototype.scrollIntoView = vi.fn();
});
afterEach(cleanup);

it("keeps what was typed in two screens while switching between them", async () => {
  const user = userEvent.setup();
  show("/a");
  await user.type(await screen.findByLabelText("/a"), "half a requisition");
  await act(async () => go("/b"));
  await user.type(await screen.findByLabelText("/b"), "half a journal");
  expect(screen.getByLabelText("/a").closest("[role=tabpanel]")).not.toBeVisible();

  await user.click(await tab(/Chart of accounts/));
  await waitFor(() => expect(screen.getByLabelText("/a")).toBeVisible());
  expect(screen.getByLabelText("/a")).toHaveValue("half a requisition");
  expect(window.location.pathname).toBe("/a");
  await user.click(await tab(/Post a journal/));
  await waitFor(() => expect(screen.getByLabelText("/b")).toBeVisible());
  expect(screen.getByLabelText("/b")).toHaveValue("half a journal");
});

it("asks before closing unsaved work; only a save that succeeded clears the mark", async () => {
  const user = userEvent.setup();
  show("/a");
  const field = await screen.findByLabelText("/a");
  await user.type(field, "x");
  await tab(/Chart of accounts, not saved/);
  await user.click(screen.getByRole("button", { name: "Save" })); // refused
  await tab(/Chart of accounts, not saved/);

  await user.click(screen.getByRole("button", { name: "Close Chart of accounts" }));
  await user.click(within(await screen.findByRole("dialog")).getByRole("button", { name: "Cancel" }));
  expect(screen.getByLabelText("/a")).toHaveValue("x");

  await user.click(screen.getByRole("button", { name: "Save" })); // works
  await waitFor(() => expect(screen.queryByText(/not saved/)).toBeNull());
  await user.click(screen.getByRole("button", { name: "Close Chart of accounts" }));
  await waitFor(() => expect(screen.queryByLabelText("/a")).toBeNull());
  expect(window.location.pathname).toBe("/");
});

it("does not ask when a screen saves and closes itself in one go", async () => {
  const user = userEvent.setup();
  show("/a");
  await user.type(await screen.findByLabelText("/a"), "x");
  await tab(/Chart of accounts, not saved/);
  await user.click(screen.getByRole("button", { name: "Save and close" }));
  await waitFor(() => expect(screen.queryByLabelText("/a")).toBeNull());
  expect(screen.queryByRole("dialog")).toBeNull();
});

it("shows no screen of a module that is not licensed", async () => {
  show("/hr");
  expect(await screen.findByText("Screen not available")).toBeVisible();
  expect(screen.queryByLabelText("/hr")).toBeNull();
});

it("brings the open tabs back after a reload", async () => {
  const first = show("/a");
  await act(async () => go("/b"));
  await tab(/Post a journal/);
  first.unmount();
  show("/b");
  await tab(/Chart of accounts/);
  expect(screen.getAllByRole("tab")).toHaveLength(3);
});

it("hides a screen's open dialog with the screen, and shows it again on return", async () => {
  const user = userEvent.setup();
  show("/a");
  await screen.findByLabelText("/a");
  const details = within(screen.getByLabelText("/a").closest("form") as HTMLElement).getByText("Details");
  await user.click(details);
  expect(await screen.findByText("Details of /a")).toBeVisible();
  await act(async () => go("/b")); // the browser's Back button, say
  await screen.findByLabelText("/b");
  await waitFor(() => expect(screen.queryByText("Details of /a")).not.toBeVisible());
  expect(document.body.style.pointerEvents).not.toBe("none");
  await act(async () => go("/a"));
  await waitFor(() => expect(screen.getByText("Details of /a")).toBeVisible());
});

it("names a tab after its record, also after a reload", async () => {
  const user = userEvent.setup();
  const { unmount } = show("/a");
  await user.click(await screen.findByRole("button", { name: "Name it" }));
  expect(await tab(/Journal 6/)).toBeVisible();
  expect(document.title).toContain("Journal 6");
  unmount();
  show("/b");
  expect(await tab(/Journal 6/)).toBeVisible();
  expect(await tab(/Post a journal/)).toBeVisible();
});
