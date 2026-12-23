# modules/ — module registry

One manifest per module (plan.md §6). The backend decides what is switched on from the licence;
these manifests describe each module (id, dependencies, permissions, menus).

| Code | Module | Status |
|---|---|---|
| `core` | Core: identity and access (always on) | **v1 built** (.NET, schema `iam`): users and roles with maker-checker, permissions from the switched-on modules only, own sign-in (PBKDF2, lockout, password history/expiry, RS256 JWT + rotating refresh tokens, JWKS) or an external OIDC provider (`Auth:Mode`), security event log; supervision per role per module (`supervised:<module>`), password strength/history/expiry from config, never-expiring passwords per user, idle timeout and session limit; organisation (one company, branches, departments) and branch scope per user in the token (`org_unit` claims, `Identity.Contracts.IOrganisation`) |
| `fin` | Finance and accounting (Ledger) | **skeleton built** (.NET) |
| `fa` | Fixed assets | **v1 built** (.NET): register, depreciation runs, disposals, additions/revaluation/impairment, location transfers |
| `inv` | Inventory | **v1 built** (.NET): items, warehouses, receipts/issues/transfers/counts, weighted average, stock card, reorder list |
| `proc` | Procurement | **v1 built** (.NET): purchase orders, goods receipts into inventory, supplier invoices with 3-way match into AP |
| `sales` | Sales | **v1 built** (.NET): sales orders, deliveries out of inventory at cost, sales invoices into AR |
| `hr` | HR and payroll | **v1 built** (.NET): employees, pay items with dated statutory rates (percent, bands, caps, relief), monthly payroll runs posting to the GL |
| `edms` | Document management | **v1 built** (.NET): folders, versioned documents in a content-addressed file store, links to records in any module (`Edms.Contracts`), retention and legal hold |
| `legal` | Legal | **v1 built** (.NET): contracts register (approval, renewals, notice dates, termination), cases with events, compliance obligations (recurring due dates), legal fees booked as AP bills, reminders |
| `crm` | CRM | **v1 built** (.NET): accounts, contacts, leads (qualify, disqualify, convert to account + contact + opportunity), opportunity pipeline with stage history and weighted amounts, activities, service tickets with priority resolve-by times |
| `pos` | Point of Sale | **v1 built** (.NET): tills (warehouse + cash account), payment methods, shifts with cash-up (expected vs counted, variance), tax-inclusive sales with change and offline-safe resync, void while open, one journal and one stock issue per shift (retryable, never twice) |
| `rpt` | Reporting | **v1 built** (.NET, schema `rpt`): one catalogue over the reports each switched-on module declares (`IReportSource` in SharedKernel; Ledger: trial balance, P&L, balance sheet), per-report permission, JSON preview, CSV/HTML export stored as runs with SHA-256, UTC schedules (daily/weekly/monthly, date tokens like `@prevMonthStart`) run for their owner with the owner's permissions |
| `edu` | Education (schools pack) | **v1 built** (.NET, schema `edu`): terms, grades with streams (Grade 6 East/West, campus per stream), subjects, subject and class teachers per year, grading scales; students (admission no = student ID), enrolment per year, stream moves, leaving, promotion by stream name (top grade graduates); fee structures per grade per term (or a slab for grades X-Y, or copied from another term with a % increase), optional items such as bus routes taken per student, bursaries and discounts (percent or fixed), billing runs with one AR invoice per student plus top-ups for lines owed later (own AR account per student, safe to rerun), fee statement per student; daily class registers with term attendance summary and report; exams (marks out of any total, entry limited to the subject teacher, publish locks), combinations per term or per year (weighted, missed parts left out), merit lists and result slips with positions in stream and grade; reports: merit list, stream ranking (leading stream), subject analysis, subject teacher and class teacher performance, grade and student trends; teacher-on-duty rosters (N teachers per school day or week, fair rotation skipping teachers away, replan from a date, swaps, who is on duty); boarding (dormitories with gender and capacity, a bed per student per term, boarders-only fee lines, term roll-over, exeats with overdue list); class timetables (generated clash-free from lessons per week, teacher unavailability and daily limits, or built by hand; add/remove/move with clash checks; fill the rest around hand-placed lessons; publish; views per teacher (`mine`), stream, grade, subject department or slot; cover for teachers away) |
| `tax` | Tax compliance (Kenya) | **v1 built** (.NET, schema `tax`): monthly obligations (Kenya defaults: VAT, PAYE, NSSF, SHIF, housing levy, WHT, WH VAT, turnover tax) with due days, filing calendar (Filed/Paid/Due/Overdue/Upcoming); returns prepared after the month end, filed with the acknowledgement number, then paid with the payment reference; VAT worked out from posted AR invoices and AP bills (`Ledger.Contracts.ITaxRegister`, base currency; standard, zero-rated and exempt sales), withholding VAT credits and the previous filed month's credit carried forward; withholding certificates received and issued (WHT/WH VAT returns from those issued); eTIMS queue of posted sales invoices with send and retry (`Tax:Etims:Mode` Off or Simulate; live OSCU/VSCU not built); reports: VAT sales and purchases schedules shaped like the iTax VAT return (CSV via `rpt`), withholding certificates, filing calendar |
| `hms` | Healthcare (hospitals pack) | **v1 built** (.NET, schema `hms`, needs `fin` and `inv`): payers (cash, insurers, schemes such as SHA, corporates) with co-pay % and pre-authorisation; price list with payer rates and exclusions; wards with numbered beds and a daily bed charge; patients (patient number = hospital ID, covers per payer, own AR account); appointments with clash checks (arriving opens the visit); visits (one open per patient, cover checked) with a queue by stage and branch scope; triage vitals (BMI), clinical notes, ICD-10 diagnoses; orders charged at the payer's terms; lab/imaging worklists with results and verification by a second person; pharmacy dispensing from inventory stock (`IStockIssuing`); admission, transfer and discharge with bed-day charges; billing split into a patient invoice and a payer invoice (claim) through AR; claim batches per payer and month; reports: bed census, revenue by department, top diagnoses, claims, drug usage |
| `prj` | Projects and job costing | **v1 built** (.NET, schema `prj`, needs `fin`): projects (non-billable, fixed price with milestones, or time and materials) with an AR customer, income account and tax code, branch scope; tasks with budget hours and cost; team with hourly cost and bill rates; timesheets (own or by the manager, quarters, 24 h a day) submitted and approved by the project manager or `prj.time.approve`, never one's own; costs typed in (markup on recharge) or sent by other modules through `IProjectCosting` (once per source key); billing of approved time and costs up to a date, or reached milestones, through AR (retry-safe reference `PRJ-<code>-<n>`); close only with nothing pending or unbilled; reports: profitability, budget vs actual by task, timesheets with billable %, WIP |
| `bnk` | Banking pack (core banking link) | **v1 built** (.NET, schema `bnk`, needs `fin`, `hr`, `core`). Not core banking: links the ERP to an independent core banking system. Maps: ERP branch to core branch, job title (optionally per department) to core roles, core GL account to ledger account. Register of core users (first load of existing users starts the access history). Sync with HR (`Hr.Contracts.IStaffDirectory`, new): joiners get a create (or enable), movers a change of roles/branch, leavers a disable approved at once (pending requests dropped); staff without maps and core users unknown to HR are listed. Maker-checker approval, one open request per staff member, sending through `ICoreBankingGateway` (Off/Simulate; product adapters later) with retries, disables first. Daily core GL totals imported (balanced) and posted as one journal per day (idempotent). Reports: access on a date, leavers with access, requests (maker/checker), GL batches |

Dev licence: `backends/dotnet/src/Zen36.Host/appsettings.json` → `Licensing:EnabledModules`.

## Setting up one client: modules, order, menu entries

Put this in the client's own settings (`appsettings.<Environment>.local.json`, or environment variables), never in the shared
`appsettings.json`:

```json
{
  "Licensing": { "EnabledModules": [ "fin", "hr", "edu" ] },
  "Menu": {
    "Order": [ "edu", "fin" ],
    "Screens": { "fin": [ "/ledger/journals/new", "/ledger/accounts" ] }
  }
}
```

- **EnabledModules**: what the client bought; the rest has no API either. The client's list replaces the default list completely.
- **Order**: these modules first in the menu, then the others; Administration last unless listed.
  In a menu of 7 or more modules those of one group stand together, groups in the order of their first module.
- **Screens**: the only menu entries shown in that module, in this order (addresses from `frontend/src/lib/screens.ts`). A module
  left out shows all of its entries. This shapes the menu, search and tabs; it is **not** a lock: the API still follows roles.
- The backend refuses to start, naming the problem, on an unknown module code or a missing one ("proc needs inv").
Signed entitlements come later (plan.md §6, "How locking and unlocking works").
