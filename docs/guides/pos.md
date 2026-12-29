---
title: ZEN36 - Point of sale
subtitle: Module guide
prepared_for: People who use or show this part of ZEN36
classification: For clients and staff
version: 1.0
date: 29 December 2026
output_name: ZEN36_Guide_pos
---

# What it is for

A till for a shop, canteen or pharmacy counter.

**Module code:** `pos`. **Works together with:** Finance, Inventory.

# Who uses it

| Person | Does | Demo user |
|---|---|---|
| Cashier | Sells, opens and closes the shift | `cashier` |
| Manager | Voids, looks at all shifts | `approver` |

# Set up once, in this order

1. **Tills**, each with its warehouse.
2. **Payment methods**, for example Cash and M-Pesa, each with its account.
3. The accounts for revenue, cost and cash differences (System settings).

# Daily work

## A day at the till

1. Sell: open a shift with the cash that is in the drawer.
2. Tap, search or scan items; choose how it is paid; several ways together are possible.
3. Give the change shown, print the receipt.
4. At the end: close the shift and count the cash. Only then does the system show the difference.

# What the system makes sure of

- A cashier sees and closes only their own shift.
- The expected cash is not shown before the count.
- Stock and ledger are posted when the shift is closed.

# Papers, lists and reports

- Shift report with sales per payment method and the difference; receipts.
- Every list and paper can be previewed and downloaded as PDF, Excel or CSV.

# Not there yet

- Selling without a connection, prices from price lists, refunds after the shift is closed.
- M-Pesa is noted as a way of paying; it is not checked with Safaricom.

> The full list of open points, with their numbers, is in the Gap register (`.claude/notes/STATE.md`). Do not promise anything from "Not there yet".
