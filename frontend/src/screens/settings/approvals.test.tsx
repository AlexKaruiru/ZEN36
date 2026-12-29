// @vitest-environment jsdom
import { screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import type { AnchorHTMLAttributes } from "react";
import { expect, it, vi } from "vitest";
import { ApprovalsCard } from "@/components/approvals";
import { fakeBackend, show } from "@/test/harness";
import ApprovalsScreen from "./approvals";

vi.mock("@/components/workspace/workspace", () => ({
  ScreenLink: (props: AnchorHTMLAttributes<HTMLAnchorElement>) => <a {...props} />,
}));
const { answers, calls } = fakeBackend();
const url = "/api/v1/iam/approvals";
const waits = (number: string, more = {}) => ({
  recordType: "fin.ar_invoice",
  number,
  about: "Hill Hotel",
  amount: 1160,
  currencyCode: "KES",
  path: `/ledger/receivables/invoices/${number}`,
  maker: "accountant",
  since: "2026-12-28T08:00:00Z",
  ...more,
});

it("lists what waits for me, and what of mine waits for others", async () => {
  const user = userEvent.setup();
  answers({ [`GET ${url}`]: [waits("INV-7"), waits("PRJ-1", { recordType: "prj.time", amount: null })] });
  show(<ApprovalsScreen />);
  const links = await screen.findAllByRole("link", { name: "Invoice INV-7" });
  expect(links[0]).toHaveAttribute("href", "/ledger/receivables/invoices/INV-7");
  expect(screen.getAllByText("KES 1,160.00").length).toBeGreaterThan(0);
  expect(screen.getAllByText("Time on project PRJ-1").length).toBeGreaterThan(0);
  expect(calls()).toContain(`GET ${url}?mine=false`);

  answers({ [`GET ${url}`]: [] });
  await user.click(screen.getByRole("radio", { name: "Mine, for others" }));
  expect(await screen.findByText("Nothing of yours waits for others")).toBeInTheDocument();
  expect(calls()).toContain(`GET ${url}?mine=true`);
});

it("shows the five longest waiting at home, with the way to the rest", async () => {
  answers({ [`GET ${url}`]: ["1", "2", "3", "4", "5", "6"].map((n) => waits(`INV-${n}`)) });
  show(<ApprovalsCard />);
  expect(await screen.findByText("Waiting for your approval: 6")).toBeInTheDocument();
  expect(screen.getByText("Invoice INV-5")).toBeInTheDocument();
  expect(screen.queryByText("Invoice INV-6")).not.toBeInTheDocument();
  expect(screen.getByRole("link", { name: "Show all" })).toHaveAttribute("href", "/approvals");
});
