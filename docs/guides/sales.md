---
title: ZEN36 - Sales
subtitle: Module guide
prepared_for: People who use or show this part of ZEN36
classification: For clients and staff
version: 1.0
date: 29 December 2026
output_name: ZEN36_Guide_sales
---

# What it is for

From a quote to an order, a delivery and an invoice.

**Module code:** `sales`. **Works together with:** Finance, Inventory.

# Who uses it

| Person | Does | Demo user |
|---|---|---|
| Salesperson | Quotes and orders | `salesmanager` |
| Storekeeper | Deliveries | `store` |
| Manager | Approves | `approver` |

# Set up once, in this order

1. **Customers** in Finance.
2. **Price lists**, prices per customer and discounts.
3. The account for cost of sales (System settings).

# Daily work

## Quote to invoice

1. Quotes, New: customer and items; the price comes from the list.
2. Accepted? Make the order from the quote.
3. Another person approves the order.
4. Deliveries, New: all or a part; stock goes down.
5. Sales invoices: made from the deliveries; it goes to receivables.

## Goods come back

1. Returns from customers, New: choose the delivery.
2. Stock goes up and a credit note is made.

# What the system makes sure of

- Only delivered goods are invoiced, each once.
- Whoever enters something cannot approve it. A correction makes the corrector the maker.
- The order keeps the price of the day it was made.

# Papers, lists and reports

- Orders still to deliver, late, or delivered but not invoiced.
- Every list and paper can be previewed and downloaded as PDF, Excel or CSV.

# Not there yet

- Credit limit checked when the order is made, reserved stock, deposits and pro-forma invoices.

> The full list of open points, with their numbers, is in the Gap register (`.claude/notes/STATE.md`). Do not promise anything from "Not there yet".
