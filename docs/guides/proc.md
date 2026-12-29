---
title: ZEN36 - Procurement
subtitle: Module guide
prepared_for: People who use or show this part of ZEN36
classification: For clients and staff
version: 1.0
date: 29 December 2026
output_name: ZEN36_Guide_proc
---

# What it is for

From an order to a supplier to a bill that matches what really came in.

**Module code:** `proc`. **Works together with:** Finance, Inventory.

# Who uses it

| Person | Does | Demo user |
|---|---|---|
| Purchasing officer | Orders and invoices | `buyer` |
| Storekeeper | Goods receipts | `store` |
| Manager | Approves | `approver` |

# Set up once, in this order

1. **Suppliers** in Finance.
2. **Items** and **Warehouses** in Inventory.
3. The account for goods received but not invoiced (System settings).

# Daily work

## Order to bill

1. Purchase orders, New: supplier, items, prices. Another person approves.
2. Send the order as PDF or by e-mail.
3. Goods receipts, New: enter what came in, all or a part. Stock goes up.
4. Supplier invoices, New: matched with what came in at the order price; it becomes a supplier bill.

## Send goods back

1. Returns to suppliers, New: choose the receipt and the quantity.
2. Stock goes down and a debit note is made.

# What the system makes sure of

- Nobody can receive more than was ordered, or bill more than was received.
- The buyer needs no access to the ledger or the stock.
- Whoever enters something cannot approve it. A correction makes the corrector the maker.

# Papers, lists and reports

- Orders still to receive, late, or received but not invoiced.
- Every list and paper can be previewed and downloaded as PDF, Excel or CSV.

# Not there yet

- Requests from staff for goods, quotations from several suppliers, a tolerance for small price differences.

> The full list of open points, with their numbers, is in the Gap register (`.claude/notes/STATE.md`). Do not promise anything from "Not there yet".
