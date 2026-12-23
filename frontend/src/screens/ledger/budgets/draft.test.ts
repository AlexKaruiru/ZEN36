import { expect, it } from "vitest";
import type { Budget } from "@/lib/api/ledger/finance";
import { addMonths, monthsFrom, rangeOf } from "@/lib/ranges";
import { draftOf, setMonth, spread, toRequest } from "./draft";

it("spreads a total like the backend: the last month takes the rest, and it adds up", () => {
  expect(spread(100, 3, 2)).toEqual([33.33, 33.33, 33.34]);
  expect(spread(100, 3, 0)).toEqual([33, 33, 34]);
  expect(spread(720000, 12, 2)).toEqual(Array(12).fill(60000));
  expect(spread(0, 2, 2)).toEqual([0, 0]);
});

it("keeps an even budget as a total and an uneven one by month", () => {
  const budget = {
    months: 3,
    lines: [
      { accountCode: "6100", amounts: [33.33, 33.33, 33.34], total: 100 },
      { accountCode: "4000", amounts: [10, 0, 5.5], total: 15.5 },
    ],
  } as Budget;
  const draft = draftOf(budget, 2);
  expect(draft.map((l) => l.months)).toEqual([null, ["10", "0", "5.5"]]);
  expect(toRequest(draft)).toEqual([
    { accountCode: "6100", total: 100 },
    { accountCode: "4000", amounts: [10, 0, 5.5] },
  ]);
});

it("makes the total follow the months, without rounding noise", () => {
  const line = setMonth({ key: 1, accountCode: "6100", total: "9", months: ["0.1", "", "3"] }, 1, "0.2");
  expect(line.total).toBe("3.3");
  expect(toRequest([{ ...line, months: ["1,000", "", "x"] }])[0]?.amounts).toEqual([1000, 0, 0]);
});

it("names periods, over the turn of the year too", () => {
  expect(rangeOf("lastMonth", "2027-01-15")).toEqual({ from: "2026-12-01", to: "2026-12-31" });
  expect(rangeOf("thisMonth", "2028-02-29")).toEqual({ from: "2028-02-01", to: "2028-02-29" });
  expect(rangeOf("lastYear", "2026-12-23")).toEqual({ from: "2025-01-01", to: "2025-12-31" });
  expect(rangeOf("toDate", "2026-12-23")).toEqual({ from: "", to: "2026-12-23" });
  expect(monthsFrom("2026-11-01", 3)).toEqual(["2026-11-01", "2026-12-01", "2027-01-01"]);
  expect(addMonths("2027-01-01", -1)).toBe("2026-12-01");
});
