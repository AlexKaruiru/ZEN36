import { expect, it } from "vitest";
import { parseDelimited, readSigned } from "@/lib/delimited";
import { importedBefore, readDay, readStatement } from "./statement-file";

it("reads CSV with quotes, semicolons or tabs", () => {
  expect(parseDelimited('\uFEFFa,"1,200.50","say ""hi"""\r\n\r\nb,2,"two\nlines"')).toEqual([
    ["a", "1,200.50", 'say "hi"'],
    ["b", "2", "two\nlines"],
  ]);
  expect(parseDelimited("a;1,5;x\nb;2,5;y")).toEqual([
    ["a", "1,5", "x"],
    ["b", "2,5", "y"],
  ]);
  expect(parseDelimited("a, b\t1,200\n")).toEqual([["a, b", "1,200"]]);
});

it("reads days with the day before the month, and refuses ones that do not exist", () => {
  for (const text of [
    "2026-12-03",
    "03/12/2026",
    "3-12-26",
    "3 Dec 2026",
    "03-DEC-26",
    "2026-12-03 10:22:33",
  ]) {
    expect(readDay(text), text).toBe("2026-12-03");
  }
  for (const text of ["12/23/2026", "31/02/2026", "3 Foo 2026", "Total", ""]) {
    expect(readDay(text), text).toBeNull();
  }
});

it("reads amounts with either sign", () => {
  expect(["1,200.50", "KES 1,200.50", "1,200.50 CR", "+1200.5"].map(readSigned)).toEqual([
    1200.5, 1200.5, 1200.5, 1200.5,
  ]);
  expect(["-1200.5", "(1,200.50)", "1,200.50 DR"].map(readSigned)).toEqual([-1200.5, -1200.5, -1200.5]);
  expect(["abc", "1.2.3", "12a"].map(readSigned)).toEqual([Number.NaN, Number.NaN, Number.NaN]);
});

it("finds the columns below the bank's own heading, with money in and out apart", () => {
  const file = readStatement(`KCB Bank,,,,
Account 1234,,,,
Txn Date,Narrative,Ref No.,Debit (KES),Credit (KES),Balance
01/12/2026,Opening balance,,,,"5,000.00"
03/12/2026,INTEREST,INT-12,0.00,"10,000.00","15,000.00"
05/12/2026,LEDGER FEE,,-250.00,,"14,750.00"
Total,,,250.00,10000.00,`);
  expect(file.lines).toEqual([
    { lineDate: "2026-12-03", description: "INTEREST", reference: "INT-12", amount: 10000 },
    { lineDate: "2026-12-05", description: "LEDGER FEE", reference: null, amount: -250 },
  ]);
  expect(file.skipped).toBe(1);
  // The totals row has both: not a line, and not to be guessed at.
  expect(file.problems).toEqual([{ row: 7, reason: "amount" }]);
});

it("says what it cannot read instead of leaving it out", () => {
  const file = readStatement(
    "date,description,amount\n12/23/2026,FEE,-5\n03/12/2026,FEE,five\n03/12/2026,,5",
  );
  expect(file.lines).toEqual([]);
  expect(file.problems.map((p) => p.reason)).toEqual(["date", "amount", "description"]);
  expect(readStatement("03/12/2026,FEE,-5").noHeader).toBe(true);
  expect(readStatement("").noHeader).toBe(false);
});

it("knows lines imported before, but allows two equal fees on one day", () => {
  const fee = { lineDate: "2026-12-05", description: "FEE", reference: null, amount: -50 };
  const lines = [{ ...fee }, { ...fee }, { ...fee, amount: -60 }];
  const repeats = importedBefore(lines, [{ ...fee, id: "s1", matchedJournalLineId: null }]);
  expect(lines.map((l) => repeats.has(l))).toEqual([true, false, false]);
});

it("knows a line again when one of the two exports has no reference", () => {
  const fee = { lineDate: "2026-12-05", description: "FEE", reference: null as string | null, amount: -50 };
  const existing = [{ ...fee, reference: "A1", id: "s1", matchedJournalLineId: null }];
  const flags = (references: (string | null)[]) => {
    const lines = references.map((reference) => ({ ...fee, reference }));
    const repeats = importedBefore(lines, existing);
    return lines.map((l) => repeats.has(l));
  };
  expect(flags([null])).toEqual([true]);
  expect(flags(["B2"])).toEqual([false]);
  expect(flags([null, "A1"])).toEqual([false, true]);
});
