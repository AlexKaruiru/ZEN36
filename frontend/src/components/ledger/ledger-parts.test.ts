import { expect, it } from "vitest";
import { payState } from "@/screens/ledger/trade/shared";
import { agingTotals } from "./aging-table";
import { allocated, oldestFirst } from "./allocations";
import { emptyLine, estimate } from "./document-lines";

it("adds up lines with tax, rounding each line to cents like the backend", () => {
  const line = (quantity: string, unitPrice: string, taxCode = "") => ({
    ...emptyLine(),
    quantity,
    unitPrice,
    taxCode,
  });
  const v16 = [{ code: "V16", rate: 16 }];
  expect(estimate([line("2", "1,000", "V16"), line("1", "50")], v16)).toEqual({
    net: 2050,
    tax: 320,
    gross: 2370,
  });
  expect(estimate([line("3", "0.335", "V16")], v16)).toEqual({ net: 1.01, tax: 0.16, gross: 1.17 });
  expect(estimate([line("", "abc")], v16)).toEqual({ net: 0, tax: 0, gross: 0 });
});

it("pays the oldest due first, to the cent, and stops when the money is used", () => {
  const doc = (id: string, dueDate: string, outstanding: number) => ({
    id,
    dueDate,
    outstanding,
    number: id,
    description: "",
  });
  const docs = [
    doc("new", "2026-12-31", 500),
    doc("old", "2026-10-01", 100.1),
    doc("mid", "2026-11-01", 200.2),
  ];
  const paid = oldestFirst(250.25, docs);
  expect(paid).toEqual({ old: "100.10", mid: "150.15" });
  expect(allocated(paid)).toBe(250.25);
  expect(oldestFirst(0, docs)).toEqual({});
});

it("never adds different currencies together", () => {
  const row = (currencyCode: string, current: number, over90: number) => ({
    code: "C",
    name: "C",
    currencyCode,
    current,
    days1To30: 0,
    days31To60: 0,
    days61To90: 0,
    over90,
    total: current + over90,
  });
  const totals = agingTotals([row("KES", 0.1, 5), row("USD", 7, 0), row("KES", 0.2, 5)]);
  expect(totals.map((t) => [t.currencyCode, t.current, t.over90, t.total])).toEqual([
    ["KES", 0.3, 10, 10.3],
    ["USD", 7, 0, 7],
  ]);
});

it("says how far an invoice is paid", () => {
  const invoice = { journalId: "j", outstanding: 100, amountPaid: 0, dueDate: "2026-12-23" };
  const on = (patch: object, day = "2026-12-23") => payState({ ...invoice, ...patch }, day);
  expect(on({ journalId: null })).toBe("none");
  expect(on({})).toBe("unpaid"); // due today is not late
  expect(on({}, "2026-12-24")).toBe("overdue");
  expect(on({ amountPaid: 50 })).toBe("partPaid");
  expect(on({ outstanding: 0 }, "2027-01-01")).toBe("paid");
});
