---
title: ZEN36 - Tester guide
subtitle: How to try it and tell us what is wrong
prepared_for: Testers and pilot users
classification: For testers
version: 1.0
date: 29 December 2026
output_name: ZEN36_Tester_Guide
---

# 1. Why we need you

The programs test themselves every day. What they cannot tell us is whether a screen is clear, whether a word is wrong, or whether your work goes differently. Try to break it. You cannot damage anything: this is a test system.

# 2. Before you start

- Open the address we gave you, in Chrome, Edge or Firefox, or on your phone.
- Every demo user has the password **123456**.
- Use invented names. **Never enter real patients, students or staff.**
- No real e-mail or SMS leaves the test system.

# 3. Who you can be

| Sign in as | To try |
|---|---|
| `accountant` and `approver` | Finance, assets, tax |
| `buyer` and `store` | Orders, receipts, stock |
| `cashier` | The till |
| `salesmanager`, `sales` | Quotes, orders, customers |
| `hrofficer` | People, leave, payroll |
| `manager`, `member` | Projects and time |
| `school`, `teacher` | School |
| `reception`, `nurse`, `doctor`, `labtech`, `pharmacist` | Hospital |
| `legal`, `banking` | Contracts; bank back-office |

# 4. Tasks

Do each with two people where it says so. Tick what worked.

1. **Invoice** (`accountant`, `approver`): bill a customer 10,000 plus VAT. Try to approve it yourself. Approve it as the other. Enter a receipt for half. Is 5,800 still open?
2. **Purchase** (`buyer`, `approver`, `store`): order 10, receive 6, try to receive 5 more. What happens?
3. **Till** (`cashier`): open a shift, sell two things, pay partly by M-Pesa, close with 50 too little. Is the difference shown after the count?
4. **Leave** (`hrofficer`): ask for two and a half days over a weekend. Is the count right?
5. **Payroll** (`hrofficer`, `approver`): preview a month and compare one person with your own calculation.
6. **School** (`teacher`, `school`): enter marks, publish, open a report card.
7. **Hospital** (`reception`, `doctor`, `pharmacist`): one visit from arrival to bill.
8. **Rejected bill** (`approver`, then `reception`): reject the invoice of a billed visit; open the visit again and bill it again. Is there one valid invoice at the end?
9. **Project** (`member`, `manager`, `accountant`): write hours, approve, bill.
10. **Phone**: repeat one task on a phone. **Dark mode**: repeat one in dark mode.

# 5. How to tell us

One message per problem: **who** you were signed in as, **where** (the screen), **what** you did, what you **expected** and what **happened**, with a picture. Say how bad it is: *stops my work*, *wrong but I can go on*, or *not nice*.

A wrong amount is always "stops my work", even if it is one cent.

# 6. What we know already

Do not report: no live eTIMS, no M-Pesa matching, no forgotten-password link, no serial numbers, no sending of claims. The list per module is at the end of each chapter of the [user guide](USER_GUIDE.md).
