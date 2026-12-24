import { expect, it } from "vitest";
import { readTotals } from "./totals-file";

it("reads a day's totals and leaves the total row out", () => {
  const file = readTotals(
    'Totals of 21 Dec\nGL Code,Account Name,Debit (KES),Credit (KES)\n10001,Vault cash,"84,500.10",\n10050,Nostro,,"72,000.05"\n40001,Fees,0,12500.05\n50000,Nothing,0,0\nTotal,,84500.10,84500.10',
  );
  expect(file.lines).toEqual([
    { coreAccount: "10001", name: "Vault cash", debit: 84500.1, credit: 0 },
    { coreAccount: "10050", name: "Nostro", debit: 0, credit: 72000.05 },
    { coreAccount: "40001", name: "Fees", debit: 0, credit: 12500.05 },
  ]);
  expect([file.debit, file.credit, file.skipped, file.problems]).toEqual([84500.1, 84500.1, 2, []]);
});

it("says which rows it cannot read", () => {
  const file = readTotals("account\tdebit\tcredit\n100 01\t5\t\n10002\tabc\t\n10003\t\t1.005\n10004\t-3\t");
  expect(file.problems).toEqual([
    { row: 2, reason: "account" },
    { row: 3, reason: "amount" },
    { row: 4, reason: "amount" },
    { row: 5, reason: "amount" },
  ]);
  expect(readTotals("10001,5,0").noHeader).toBe(true);
  expect(readTotals("").noHeader).toBe(false);
});
