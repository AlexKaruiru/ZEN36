---
title: ZEN36 - Healthcare
subtitle: Module guide
prepared_for: People who use or show this part of ZEN36
classification: For clients and staff
version: 1.0
date: 29 December 2026
output_name: ZEN36_Guide_hms
---

# What it is for

A clinic or hospital from the front desk to the bill and the claim.

**Module code:** `hms`. **Works together with:** Finance, Inventory.

# Who uses it

| Person | Does | Demo user |
|---|---|---|
| Reception | Patients, appointments, billing | `reception` |
| Nurse | Vital signs, wards | `nurse` |
| Doctor | Notes, diagnoses, orders | `doctor` |
| Laboratory | Results | `labtech` |
| Pharmacist | Dispenses | `pharmacist` |

# Set up once, in this order

1. **Hospital set-up**: payers (cash, insurers, SHA) with their co-payment, then services with prices, wards and beds.
2. The pharmacy's warehouse and the accounts (System settings).

# Daily work

## A visit

1. Patients: find or register; open a visit with who pays.
2. Queue and triage: the nurse measures.
3. The doctor writes notes, the diagnosis and orders.
4. Laboratory: enter the result; a second person confirms it.
5. Pharmacy: dispense; stock goes down.
6. Billing: check and choose Bill now. The patient's and the payer's parts become two invoices.

## Finance rejected an invoice

1. Billing, open the visit. It says that an invoice was rejected.
2. Open again, correct what was wrong, Bill now. Only the rejected part gets a new invoice.

## Claims

1. Billing, Claims: choose the payer and the month, mark them as sent with a batch number.

# What the system makes sure of

- Notes and vital signs are never changed; a correction is a new entry.
- Reception does not see medical notes.
- A result counts only after a second person confirmed it.
- A payer that asks for a pre-authorisation cannot be billed without its number.

# Papers, lists and reports

- Beds in use, income per department, top diagnoses, claims, use of medicines.
- Every list and paper can be previewed and downloaded as PDF, Excel or CSV.

# Not there yet

- Sending claims to SHA or insurers electronically, theatre, drug charts on the ward, deposits.
- **The system is not certified by the Digital Health Agency.**

> The full list of open points, with their numbers, is in the Gap register (`.claude/notes/STATE.md`). Do not promise anything from "Not there yet".
