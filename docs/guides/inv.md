---
title: ZEN36 - Inventory
subtitle: Module guide
prepared_for: People who use or show this part of ZEN36
classification: For clients and staff
version: 1.0
date: 29 December 2026
output_name: ZEN36_Guide_inv
---

# What it is for

What is in which store, what it cost and when to order again.

**Module code:** `inv`. **Works together with:** Finance; Procurement, Sales, Point of sale and Healthcare use its stock.

# Who uses it

| Person | Does | Demo user |
|---|---|---|
| Storekeeper | Receives, issues, moves, counts | `store` |
| Manager | Approves stock documents | `approver` |

# Set up once, in this order

1. **Warehouses**, for example Main, Shop, Pharmacy.
2. **Items**: code, unit, accounts and the level to order again at.
3. Opening stock: a stock document of the kind Receive.

# Daily work

## Move goods

1. Stock documents, New: receive, issue, move or count.
2. Another person approves. Quantity and value change at that moment.

## Count the store

1. Stock documents, New, Count: enter what is really there.
2. The difference is posted after approval.

## See what to order

1. Reorder list: items under their level, per warehouse.

# What the system makes sure of

- Stock never goes below zero.
- Value follows the average cost; the ledger moves with the stock.
- Whoever enters something cannot approve it. A correction makes the corrector the maker.
- A refused posting is kept with its reason and can be posted again.

# Papers, lists and reports

- Stock balances per warehouse and a stock card per item.
- Every list and paper can be previewed and downloaded as PDF, Excel or CSV.

# Not there yet

- Batches and expiry dates, several units per item, item groups.

> The full list of open points, with their numbers, is in the Gap register (`.claude/notes/STATE.md`). Do not promise anything from "Not there yet".
