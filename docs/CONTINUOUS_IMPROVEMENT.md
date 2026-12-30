---
title: ZEN36 - Continuous improvement
subtitle: How ZEN36 keeps getting closer to the best ERPs in Africa and the world
prepared_for: The ZEN36 team
classification: Internal
version: 1.0
date: 29 December 2026
output_name: ZEN36_Continuous_Improvement
---

# 1. What this document is for

Four documents work together. Each has one job, so nothing is written twice.

| Document | Question it answers |
|---|---|
| [Benchmark](research/BENCHMARK.md) | What do the law, the standards and the market ask today? |
| [Road to 80%](ROAD_TO_80.md) | Which gaps do we close next? |
| Gap register (`.claude/notes/STATE.md`) | What is not built, per module, in .NET, the screens and Java? |
| **This document** | How do we keep learning, which integrations do we need, and how do we compare with the best? |

# 2. The loop

Improvement is a habit with a calendar, not a project.

| When | What | Result |
|---|---|---|
| Every change | Contract first, both backends, a test, a trial in the browser, the guide | Gap register cell set to done with the date |
| Every month | Ask three users what slowed them down; read the errors in the logs | New rows in the gap register |
| Every quarter | Read the sources in section 6; look at one competitor module side by side with ours | Benchmark updated, new rows |
| Every quarter | Restore a backup on another machine; update packages; run the dependency scan | A line in the test log |
| Every June and July | Finance Bill and Finance Act: rates, levies, forms | New dated rates, checked by an accountant |
| Every January and February | NSSF limits, return forms, school calendar | New dated rates |
| Every year | Score all areas again from zero; ask someone from outside to try the demo | New score with reasons |

A finding from research goes through four questions before it is built:

1. Does the **law** ask for it? Then it has a date, and it goes first.
2. Does a **client** lose money or time without it? Then it is next.
3. Do **all leading ERPs** have it? Then a buyer will ask: plan it.
4. Is it **new and interesting** only? Write it down, look again next quarter.

# 3. Integrations

General guides on ERP integration name the same systems again and again: CRM, online shops, warehouses, HR and payroll, banks and payments, business intelligence and trading partners [1][2]. They are mostly written by vendors, so the order below is ours: what a Kenyan client asks for first.

## 3.1 The rules for every integration

1. **One door per kind.** A module talks to an interface ("a payment provider"), never to a brand. M-Pesa and a bank are two adapters behind the same door.
2. **Nothing waits for the outside.** A sale is saved first, then sent. If the other side is down, it stays in a queue and is tried again.
3. **Nothing happens twice.** Every message has its own number; the same one received again changes nothing.
4. **Incoming money and documents are checked.** Signature, amount, account; what does not match waits for a person.
5. **Secrets stay out of the code** and out of git, one set per client.
6. **A simulator for each**, so that demos and tests never need the real service. eTIMS already works this way.
7. **A person can see it.** Each has a screen with what was sent, what failed and a button to send again.

## 3.2 The list

*State*: Built, Prepared (our side exists, not connected), Open. *Outside*: what we need from somebody else.

| # | Integration | What it gives | State | Outside |
|---|---|---|---|---|
| IG-01 | **KRA eTIMS** (OSCU or VSCU) | Signed invoices and credit notes; bills checked against KRA | Prepared: queue and simulator (TX-01) | KRA registration and certification |
| IG-02 | **M-Pesa in** (STK push, C2B paybill and till) | Customers pay from an invoice, fees and till sales match by themselves | Open | Daraja account and a paybill per client |
| IG-03 | **M-Pesa out** (B2C, B2B) | Salaries, refunds, suppliers and petty cash | Open | A commercial agreement with Safaricom for some products [3] |
| IG-04 | **Bank payment files** (EFT, RTGS, Pesalink) | Salaries and supplier runs uploaded to the bank | Open (HR-09, AP-03) | The file layout of each bank |
| IG-05 | **Bank statements** (CSV, MT940, CAMT.053) | Daily reconciliation without typing | CSV built; the rest open (CB-02) | Sample files |
| IG-06 | **iTax files** (VAT, PAYE, withholding) | The return uploaded, not typed | Open (TX-05, HR-11) | Current KRA templates |
| IG-07 | **E-mail** | Invoices, payslips, reminders, reset links | Built, waits for a mailbox | A sender address per client |
| IG-08 | **SMS and WhatsApp** | Reminders, one-time codes, fee balances to parents | Open (ID-04) | A provider and a sender name |
| IG-09 | **Connected apps and webhooks** | The client's own apps read, write and are told | Apps with keys: built 2026-12-29. Sending us records (incoming webhooks): built 2026-12-30. Telling them (outgoing webhooks): open (OA-03) | - |
| IG-10 | **Company sign-in** (OIDC: Microsoft, Google) | One password; people who leave lose access at once | Prepared: external mode (ID-08) | The client's directory |
| IG-11 | **SHA claims** (FHIR R4) | Claims and pre-authorisations sent electronically | Open (HM-23) | Certification by the Digital Health Agency |
| IG-12 | **Online shop** (WooCommerce, Shopify, our own) | Orders in, stock and prices out | Open | - |
| IG-13 | **Attendance devices** | Clock-in without typing | Prepared: devices can call us (HR-50) | One device to test with |
| IG-14 | **Till hardware** (receipt printer, drawer, scanner, scale, card terminal) | A till that feels like a till | Open (PS-01) | Devices |
| IG-15 | **Core banking** | Staff access and ledger postings for banks | Prepared: simulator | A real core system |
| IG-16 | **Excel and business intelligence** | Import and export of every list; read access for Power BI | Export built; import partly | - |
| IG-18 | **Moving a client from an old system** | Import from Excel, opening balances, comparison old against new | Plan: `research/DATA_MIGRATION.md`; open (MG-01 to MG-08) | - |
| IG-17 | **AI assistant through a safe door** (for example an MCP server) | A client's own assistant can ask and draft, with that user's permissions | Researched: `research/AI_AND_INTEGRATIONS.md`; connected apps are its base | - |
| IG-18 | **E-signature** | Contracts and offers signed on screen | Open | A provider accepted in Kenya |
| IG-19 | **Cross-border payments** (PAPSS through Pesalink) | Pay suppliers in other African countries in shillings | Later | A bank that offers it [4] |

## 3.3 The order

1. **First: IG-02, IG-04, IG-09.** Money that matches by itself is felt every day, bank files need no agreement, and connected apps make the later ones cheap.
2. **Then: IG-01, IG-06, IG-08.** Asked by law or by every client, but each waits for someone outside. Start the registrations now.
3. **Then: IG-05, IG-10, IG-14, IG-12.**
4. **When a client needs it: the rest.**

# 4. One product, many countries

Electronic tax invoices are arriving across the continent. The dates below come from trackers and newspapers that do not always agree, so check with the tax authority before a sale.

| Country | System | What we found | For ZEN36 |
|---|---|---|---|
| Kenya | eTIMS | Live; returns are checked against it | The first adapter |
| Uganda | EFRIS | Widened to twelve priority sectors [5] | Second: same idea, similar trade |
| Tanzania | VFD | Virtual fiscal devices | Third |
| Rwanda | EBM | Mandatory for years, version 2 | When asked |
| Zambia | Smart Invoice | Mandatory for VAT-registered businesses since July 2024 [6] | When asked |
| Nigeria | Merchant buyer solution | In stages, large taxpayers first [6] | When asked |
| Ethiopia | - | Rules first, start not dated [6] | Watch |

**What a country pack contains:** tax codes, payroll bands and levies with dates, the e-invoice adapter, bank and return files, public holidays, languages, a chart of accounts and test cases checked by a local accountant. A new country must never need a change in a module.

Payments move the same way. Kenya's large-value system already uses ISO 20022 [7], the central bank plans a fast payment system [8], and Pesalink connects to PAPSS for payments in local currencies [4]. So our payment data follows ISO 20022 fields from the start.

# 5. How we compare

The strengths of others are from general knowledge of the products, not from a measured test. Our column is what is built today.

| Product | What it is best at | Where we are | What we learn |
|---|---|---|---|
| SAP S/4HANA, Business One | Depth of finance and control, every industry | Approvals, audit and one posting engine: strong. Cost centres, consolidation: open | Controls the auditor can test |
| Oracle NetSuite | Many companies in one system, live figures | One company per installation | Dashboards; group accounts |
| Microsoft Dynamics 365 Business Central | Works with Excel and Outlook, a marketplace of add-ons | Export yes, no add-ons | Connected apps; edit in Excel |
| Odoo | Every app in one place, easy to try, very large community | As many modules, less depth in stock and production | Friendly start, demo data, ready settings per trade |
| Sage, QuickBooks, Zoho | Known by African accountants, simple, local partners | More modules; accountants do not know us yet | Reports with familiar names; a course for accountants |
| ERPNext | Open and cheap, active in Africa and India | Similar width; ours has two backends and one contract | Forms a client can extend |
| Local systems (schools, clinics, SACCOs) | Built around one trade and M-Pesa | The trades are there, M-Pesa is not | IG-02 decides many of these sales |

**What we do not have at all, and they do:** production (bills of materials, work orders), several companies in one system with group accounts, subscriptions, field service, quality control, and a mobile app. Production and several companies are the two that lose the most sales, so they are the first candidates after 80%.

**Where we can lead:**

1. **One system for a group that runs a school, a clinic and a shop**, with one ledger. Few products do this without partners' add-ons.
2. **Kenyan rules as dated data**, so a new Finance Act is an entry.
3. **Works when the internet or KRA does not.** Queues exist; the offline till is open.
4. **Plain words on every screen.** People without an accounting degree can use it.
5. **The client chooses .NET or Java** and keeps the data in a normal PostgreSQL database.

# 6. What we read, and how often

| Subject | Source | How often |
|---|---|---|
| Tax, eTIMS | KRA site and notices, Kenya Gazette, the yearly alerts of the large audit firms | Every month; June and July every week |
| Payroll | NSSF, SHA, Housing Levy notices | Every quarter |
| Health | Digital Health Agency, SHA, the Kenyan FHIR guide | Every quarter |
| Schools | KNEC, Ministry of Education | Every term |
| Data protection | ODPC guidance and decisions | Every quarter |
| Accounting | IFRS Foundation, ICPAK | Twice a year |
| Payments | Central Bank of Kenya, Safaricom developer portal, Pesalink | Every quarter |
| Security | OWASP, notices for .NET, Java, PostgreSQL and npm packages | Every month |
| Screens | W3C; WCAG 2.2 is also ISO/IEC 40500:2025 [9] | Twice a year |
| Competitors | Release notes of Odoo, Business Central, NetSuite, SAP, ERPNext | At each large release |

# 7. Bets for the next three years

| Bet | Why | First small step | Stop if |
|---|---|---|---|
| **AI that drafts, people who approve** | Every large vendor goes there | Read a supplier's bill from its PDF into a draft | It is wrong more often than typing |
| **Real-time tax** | Authorities already compare invoices with returns | A page: what KRA knows against what we booked | - |
| **Money that matches by itself** | M-Pesa and bank messages carry a reference | IG-02 on invoices and school fees | - |
| **Work on the phone** | Approvals and sales happen away from a desk | Approvals and leave as an app-like page | Nobody uses it in three months |
| **Low-code** | Every client wants "one more field" | Own fields on customers, items and employees | It slows down reports |
| **Passkeys** | Passwords are the usual way in for thieves | Authenticator codes, then passkeys (ID-03, ID-05) | - |

# 8. How we know that it works

| Measure | Now | Goal end of 2027 |
|---|---|---|
| Average score | 70% | 85% |
| Areas under 70% | see the table in STATE.md | none |
| Routes that answer the same on both backends | all | all, checked on every change |
| Integrations live with a real client | 0 | 5 |
| Clients that closed a full month in ZEN36 | 0 | 3 |
| Oldest restore of a backup | never tried | under 3 months |
| Days from a new rate being published to being in the system | not measured | 5 |

> The two zeros matter more than the 70%. The best ERPs are good because thousands of companies closed their months in them. One pilot client teaches more than ten new features.

# 9. Sources

1. [ERP Research: ERP integration in 2026](https://erpresearch.com/en-us/erp-integration)
2. [NetSuite: ERP integrations](https://www.netsuite.com/portal/resource/articles/erp/erp-integrations.shtml)
3. [What Daraja 3.0 changed for developers](https://dev.to/ronnyabuto/what-daraja-30-actually-changed-for-developers-and-what-it-did-not-3ek4); [TechCabal: Safaricom overhauls the M-Pesa API platform](https://techcabal.com/2025/11/25/safaricom-overhauls-m-pesa-api-platform/); [Laravel package on products enabled per app](https://packagist.org/packages/starnerz/laravel-daraja)
4. [PAPSS: Pesalink and PAPSS in Kenya](https://papss.com/?p=10549)
5. [Further Africa: Uganda e-invoicing expands to 12 sectors](https://furtherafrica.com/2026/08/28/uganda-e-invoicing-expands-to-12-priority-sectors/)
6. [VATupdate: e-invoicing in Africa, January 2026](https://www.vatupdate.com/2026/01/22/e-invoicing-reforms-accelerate-across-africa-key-developments-and-timelines-as-of-january-2026/); [KPMG: E-invoicing in Africa](https://assets.kpmg.com/content/dam/kpmgsites/za/pdf/2026/08/E-Invoicing-in-africa.pdf)
7. [KEPSS moved to ISO 20022](https://ffnews.com/newsarticle/paytech/successful-migration-of-the-kenya-electronic-payment-and-settlement-system-to-the-iso20022-global-messaging-standard)
8. [Techpoint: CBK instant payments](https://techpoint.africa/news/cbk-instant-payments-transfer-solution/); [CBK: draft National Payment System Policy 2026](https://www.centralbank.go.ke/wp-content/uploads/2026/09/Draft-National-Payment-System-Policy-2026.pdf)
9. [W3C: WCAG 2.2 is an ISO standard](https://www.w3.org/WAI/news/2025-10-21/wcag22-iso)

**Not found:** a trustworthy comparison of ERP products in Kenya or Africa, Pesalink's technical terms, and Kenyan open banking rules. Ask the banks and two local accountants instead.
