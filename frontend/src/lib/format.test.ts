import { expect, it } from "vitest";
import { addDays, endOfMonth, formatDate, parseAmount, today } from "./format";

it("handles days without a time zone moving them", () => {
  expect(formatDate("2026-12-01")).toMatch(/^01 Dec\w* 2026$/);
  expect(addDays("2026-12-31", 1)).toBe("2027-01-01");
  expect(endOfMonth("2028-02-01")).toBe("2028-02-29");
});

it("knows today where the user is, also just after midnight", () => {
  const justAfterMidnight = new Date(2026, 11, 23, 0, 30);
  expect(today(justAfterMidnight)).toBe("2026-12-23");
});

it("reads amounts as people type them, and nothing else", () => {
  expect(["1,250.50", " 1 000 ", ".5", "12."].map(parseAmount)).toEqual([1250.5, 1000, 0.5, 12]);
  expect(["", ".", "abc", "1.2.3", "-5", "1e5"].every((t) => Number.isNaN(parseAmount(t)))).toBe(true);
});
