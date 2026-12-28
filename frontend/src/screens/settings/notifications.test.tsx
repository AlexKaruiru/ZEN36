// @vitest-environment jsdom
import { act, fireEvent, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import type { AnchorHTMLAttributes } from "react";
import { afterEach, beforeEach, expect, it, vi } from "vitest";
import { useWhilePresent } from "@/components/notifications";
import { NotificationBell } from "@/components/shell/notification-bell";
import { fakeBackend, show } from "@/test/harness";
import NotificationsScreen from "./notifications";

const open = vi.fn();
vi.mock("@/components/workspace/workspace", () => ({
  ScreenLink: ({ onClick, href, ...props }: AnchorHTMLAttributes<HTMLAnchorElement>) => (
    <a
      href={href}
      onClick={(event) => {
        onClick?.(event);
        event.preventDefault();
        open(href);
      }}
      {...props}
    />
  ),
}));
const { answers, sent, calls } = fakeBackend();
beforeEach(() => {
  open.mockReset();
});
afterEach(() => {
  vi.useRealTimers();
});

const url = "/api/v1/iam/notifications";
const notice = (id: string, kind: string, number: string, more = {}) => ({
  id,
  category: "Approvals",
  kind,
  recordType: "fin.ar_invoice",
  number,
  name: null,
  actor: "accountant",
  remarks: null,
  due: null,
  path: `/ledger/receivables/invoices/${id}`,
  createdAt: "2026-12-28T08:00:00Z",
  readAt: null,
  closedAt: null,
  ...more,
});
const rows = [
  notice("1", "waiting", "INV-7"),
  notice("2", "rejected", "INV-5", { category: "Decisions", actor: "approver", remarks: "wrong price" }),
  notice("3", "tax.return", "2026-11", {
    category: "Reminders",
    recordType: null,
    actor: null,
    name: "VAT",
    due: "2026-12-20",
    path: "/tax/calendar",
  }),
];
const prefs = {
  approvals: "App",
  decisions: "App",
  reminders: "Off",
  tickets: "App",
  mailTo: "ann@example.com",
};

it("counts on the bell, opens what it is about and marks it read", async () => {
  const user = userEvent.setup();
  answers({
    [`GET ${url}/count`]: { unread: 3 },
    [`GET ${url}`]: rows,
    [`POST ${url}/read`]: { unread: 2 },
  });
  show(<NotificationBell />);
  await user.click(await screen.findByRole("button", { name: "Notifications, 3 unread" }));
  const entry = await screen.findByRole("menuitem", { name: /Invoice INV-7 waits for your approval/ });
  expect(entry).toHaveTextContent("From accountant");
  expect(screen.getByText("By approver: wrong price")).toBeInTheDocument();
  expect(screen.getByText("Tax return 2026-11 VAT")).toBeInTheDocument();
  expect(screen.getByText(/^Late: was due/)).toBeInTheDocument();
  await user.click(entry);
  expect(open).toHaveBeenCalledWith("/ledger/receivables/invoices/1");
  await waitFor(() => expect(sent(`POST ${url}/read`)).toEqual({ ids: ["1"] }));
});

it("shows no number when there is nothing new, or the server does not answer", async () => {
  const user = userEvent.setup();
  answers({ [`GET ${url}/count`]: { unread: 0 }, [`GET ${url}`]: [] });
  show(<NotificationBell />);
  await user.click(screen.getByRole("button", { name: "Notifications" }));
  expect(await screen.findByText("Nothing new")).toBeInTheDocument();
});

it("lists them, marks all as read and keeps the choice", async () => {
  const user = userEvent.setup();
  answers({
    [`GET ${url}`]: rows,
    [`GET ${url}/preferences`]: prefs,
    [`PUT ${url}/preferences`]: prefs,
    [`POST ${url}/read`]: { unread: 0 },
  });
  show(<NotificationsScreen />);
  expect((await screen.findAllByText("Invoice INV-5 is rejected")).length).toBeGreaterThan(0);
  expect(calls()).toContain(`GET ${url}?unread=true&take=500`);
  await user.click(screen.getByRole("button", { name: "Mark all as read" }));
  await waitFor(() => expect(sent(`POST ${url}/read`)).toEqual({ ids: null }));

  await user.click(screen.getByRole("button", { name: "What you hear about" }));
  const dialog = await screen.findByRole("dialog");
  expect(dialog).toHaveTextContent("Emails go to ann@example.com");
  const first = within(dialog).getByRole("group", { name: "Something waits for my approval" });
  await user.click(within(first).getByRole("radio", { name: "Here and by email" }));
  await user.click(within(dialog).getByRole("button", { name: "Save" }));
  await waitFor(() =>
    expect(sent(`PUT ${url}/preferences`)).toEqual({
      approvals: "AppAndMail",
      decisions: "App",
      reminders: "Off",
      tickets: "App",
    }),
  );
});

it("offers no email where the server cannot send it", async () => {
  const user = userEvent.setup();
  answers({ [`GET ${url}`]: [], [`GET ${url}/preferences`]: { ...prefs, mailTo: null } });
  show(<NotificationsScreen />);
  await waitFor(() => expect(screen.getByRole("button", { name: "What you hear about" })).toBeEnabled());
  await user.click(screen.getByRole("button", { name: "What you hear about" }));
  expect(within(await screen.findByRole("dialog")).queryByText("Here and by email")).toBeNull();
});

function Asker({ ask }: { ask: () => void }) {
  useWhilePresent(ask, 30_000);
  return null;
}

it("stops asking when nobody is there, so the session can end, and asks at once when they are back", () => {
  vi.useFakeTimers();
  const ask = vi.fn();
  show(<Asker ask={ask} />);
  act(() => vi.advanceTimersByTime(4 * 60_000));
  expect(ask).toHaveBeenCalledTimes(8);
  act(() => vi.advanceTimersByTime(60 * 60_000));
  const before = ask.mock.calls.length;
  expect(before).toBeLessThanOrEqual(10);
  fireEvent.pointerMove(window);
  expect(ask).toHaveBeenCalledTimes(before + 1);
  fireEvent.keyDown(window);
  expect(ask).toHaveBeenCalledTimes(before + 1);
});
