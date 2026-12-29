---
title: ZEN36 - Benchmark
subtitle: What a leading ERP must do in Kenya in 2027, and where ZEN36 stands
prepared_for: Everyone who builds, sells or scores ZEN36
classification: Internal
version: 1.0
date: 29 December 2026
output_name: ZEN36_Benchmark
---

# 1. How to use this

Each rule below has a source and points at rows of the Gap register (`.claude/notes/STATE.md`). An area is not scored above 80% while a rule marked **Must** for it is open. Look at the dates again every quarter and after every Finance Act.

> Most sources on tax are accountants' and newspapers' summaries, read through search. A figure becomes a setting in ZEN36 only after it was checked at the source (KRA, NSSF, SHA, the Kenya Gazette) or by an accountant.

# 2. Law and regulation in Kenya

| Rule | What it asks of the system | Weight | ZEN36 today |
|---|---|---|---|
| KRA checks income tax returns against eTIMS, withholding and customs data from the 2026 year of income [1][2] | A cost without an eTIMS invoice may not be deductible: record the supplier's eTIMS number on a bill, list the bills without one, compare sales with eTIMS before filing | Must | Supplier's number not checked; TX-01, TX-11 |
| Fixed penalty for not issuing eTIMS invoices (Finance Act 2026) [3][4] | Every sale, till receipts too, is signed; a queue that survives an outage; credit notes signed where the invoice was | Must | Queue and simulator built, live link waits for KRA: TX-01, AR-03, PS-08 |
| Withholding tax widened: scrap metal 1.5%, card and merchant fees as professional fees [3][5] | Rates are dated data per kind of payment, taken off when a supplier is paid | Must | Certificates are kept, but nothing is taken off by itself: AP-02, TX-03 |
| VAT: payment and platform fees are standard rated; bad debt refund within three years [3][5] | Tax codes are dated; a list of old unpaid invoices with VAT | Should | Tax codes dated; list open |
| PAYE bands unchanged by the Finance Act 2026 [3] | Dated bands | Done | Dated in payroll |
| NSSF year 5 starts in February 2027, limits not published yet [6] | New limits entered as a dated rate, without a release; Tier I and II apart | Must | Dated; HR-13 open. **Enter the limits when gazetted** |
| SHA claims only from a certified hospital system; draft national standard is FHIR R4 with ICD-11 codes [7][8][9] | ICD-11, patient identity, claim and pre-authorisation as FHIR resources; certification by the Digital Health Agency | Must for hospitals | HM-15, HM-21, HM-23 |
| Data protection: tell the regulator of a breach within 72 hours; registration renewed [10][11] | Who read what, export and erasure on request, retention periods, encryption of sensitive fields, a breach procedure | Must | Changes are audited, reading is not: HR-35, DM-02, DM-07 |
| CBE schools: eight achievement levels, no total over subjects; 20:20:60 weighting [12][13] | Grading by levels beside percentages, no forced ranking, pathways in senior school | Must for schools | Scales can hold eight levels; reports still rank: ED-10, ED-11 |

# 3. Accounting standards

- **IFRS 18** replaces IAS 1 for years from 1 January 2027, with 2026 shown again in the new form [14][15]. Income and expenses fall in five categories (operating, investing, financing, income tax, discontinued), with two required subtotals: operating profit, and profit before financing and income tax. **Must**: a category per account and the new profit and loss with last year beside it (GL-03, GL-04).
- **IAS 7** loses the choice of where interest and dividends sit, from the same day [16]. **Must**: a cash-flow statement (GL-05).
- **IFRS 15, 16, 9**: revenue over time in projects (PJ-10), leases, expected loss on receivables. **Later**.

# 4. What the market leaders ship

| Product | Direction in 2026 | What we take from it |
|---|---|---|
| Odoo 20 [17] | Help with bookkeeping for people who are not accountants; parent accounts instead of account groups; goods and invoices that arrive at different times made visible; supplier quality | Parent accounts, a page for received but not billed, supplier evaluation |
| Business Central, wave 2 of 2026 [18] | Agents for supplier bills and employee expenses, reimbursement with approval | Expense claims by staff; reading a bill from its PDF as a **draft** |
| SAP [19] | Agents behind a layer of governance; a "clean core" | Our golden rule 10 already says it: AI drafts, a person approves, all is audited |
| The market [20][21] | Modular ERP, more add-ons through APIs, low-code changes | Modules by licence exist; connected apps and webhooks are open: OA-01 to OA-06 |

**Basics every buyer expects**, whatever the brand: requisition to payment; quote to cash with credit limits; batches, units and expiry; bank files for salaries and suppliers; employee loans; dashboards; import from Excel; forgotten password and two-step sign-in; mail that leaves the building.

# 5. Engineering standards

| Standard | Rule for ZEN36 | State |
|---|---|---|
| OWASP Top 10 of 2025: supply chain failures and mishandled exceptional conditions are new, misconfiguration is second [22] | Pinned packages and a list of them, safe defaults, one shape for errors, dependency scan in CI | Pinned; no CI, no scan |
| NIST SP 800-63B-4: long passwords, no forced mix of characters, passkeys resist phishing [23][24] | At least 64 characters accepted; two-step sign-in, then passkeys | ID-03, ID-05 |
| WCAG 2.2 level AA, now also ISO/IEC 40500:2025 [25] | Keyboard for everything, visible focus, contrast in every theme, 24 px targets | Built that way, never measured |
| OpenAPI contract first, one error format (RFC 9457) | Both backends answer the same | **Done**: 705 of 705 routes |
| OpenTelemetry | Traces and numbers from both backends | Open |
| Recovery | Backup every day, restore tried every quarter, written targets | Open: the weakest area |

# 6. Future proof: what we decide now

1. **Rules are data with dates.** No tax, levy or grade scale is code. A new Finance Act is an entry, not a release.
2. **Countries are packs.** Kenya first; a gateway per tax authority (eTIMS, EFRIS, VFD) behind one interface.
3. **Standards at the edges.** FHIR for health, ISO 20022 for bank files, OpenAPI and signed webhooks for the rest.
4. **AI behind the same door.** An agent signs in as itself, has permissions, makes drafts, and a person approves.
5. **One contract, two backends.** A client is never tied to a technology.
6. **Data can leave.** Every list exports; a client's whole database is theirs.

# 7. Sources

1. [KPMG: eTIMS and data driven validation](https://kpmg.com/ke/en/insights/2026/01/eTIMS-and-the-shift-to-data-driven-income-and-expense-validation.html)
2. [EY: KRA to validate income and expenses](https://taxnews.ey.com/news/2025-2471-kenya-revenue-authority-to-validate-income-and-expenses-in-income-tax-returns)
3. [EY: Kenya enacts Finance Act, 2026](https://www.ey.com/en_gl/technical/tax-alerts/kenya-enacts-finance-act-2026)
4. [Renol Consulting: Finance Act 2026 for SMEs](https://renolconsulting.com/insights/kenya-finance-act-2026-sme-changes-deadlines/)
5. [KPMG: Tax measures in Finance Act, 2026](https://kpmg.com/us/en/taxnewsflash/news/2026/07/kenya-tax-measures-finance-act-2026-cbc-reporting.html)
6. [Duara360: NSSF fifth phase](https://duara360.com/news/nssf-deductions-february-2027-fifth-phase/)
7. [Kenya eClaims FHIR guide (draft)](https://build.fhir.org/ig/IntelliSOFT-Consulting/Kenya-eClaims-FHIR-IG/)
8. [AfyaLink: claim integration](https://afyalink.dha.go.ke/claim-integration)
9. [allAfrica: SHA digital health rules](https://allafrica.com/stories/202609010210.html)
10. [Kenyans.co.ke: ODPC on exposed data](https://www.kenyans.co.ke/news/129730-odpc-outlines-steps-companies-must-take-when-kenyans-personal-data-exposed)
11. [CMS: expired registration certificates](https://cms.law/en/ken/news-information/odpc-gives-data-controllers-and-processors-14-days-to-renew-expired-registration-certificates)
12. [Standard: how KNEC awards grades](https://www.standardmedia.co.ke/education/article/2001564106/kjsea-explained-how-knec-awards-grades-as-ranking-culture-resurfaces)
13. [Standard: no aggregate scores](https://standardmedia.co.ke/business/amp/education/article/2001536611/kjsea-does-not-provide-aggregate-scores-exams-body-clarifies)
14. [BDO: IFRS 18](https://www.bdo.co.uk/en-gb/insights/audit-and-assurance/ifrs-us-gaap-and-international-gaap/ifrs-18-presentation-and-disclosure-in-financial-statements)
15. [ESMA: public statement on IFRS 18](https://www.esma.europa.eu/sites/default/files/2026-02/ESMA32-193237008-9180_Public_Statement_IFRS_18.pdf)
16. [KPMG: IFRS 18 and the cash-flow statement](https://kpmg.com/us/en/articles/2026/ifrs-18-changes-statement-cash-flows.html)
17. [Cybrosys: new in Odoo 20](https://www.cybrosys.com/odoo/odoo-20-features/)
18. [Rand Group: Business Central fall 2026](https://www.randgroup.com/insights/microsoft/dynamics-365/business-central/dynamics-365-business-central-2026-update-whats-new-this-fall/)
19. [TechTarget: AI in ERP](https://www.techtarget.com/it-strategy/news/366651906/Vendors-fortify-AI-in-ERP-to-assure-buyers-deter-frontier-AI-rivals)
20. [TechTarget: ERP trends 2026](https://www.techtarget.com/enterprise-software/feature/Top-ERP-trends-to-know-about-for-2026)
21. [CIO: more AI, more add-ons](https://cio.com/article/4121113/erp-in-2026-more-ai-more-best-of-breed-add-ons.html)
22. [OWASP Top 10 2025](https://owasp.org/Top10/2025/0x00_2025-Introduction/)
23. [NIST SP 800-63B-4](https://csrc.nist.gov/pubs/sp/800/63/B/4/final)
24. [Netwrix on the NIST password rules](https://netwrix.com/en/resources/blog/nist-password-guidelines/)
25. [W3C: WCAG 2.2 is an ISO standard](https://www.w3.org/WAI/news/2025-10-21/wcag22-iso)

**Not confirmed at the source:** the amounts of the eTIMS penalty (summaries differ), the last date for hospitals to leave the SHA portal (30 September or 30 October 2026), and the points of the CBE levels. OpenTelemetry is from general knowledge, not looked up.
