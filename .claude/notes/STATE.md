# Where we stopped

Updated by `/zen-handoff`. Read this first on a new PC or in a new session.

## Now
- **Start here (2026-12-31):** offers (FD-06), shipments (WD-01) and goods on the way (WD-02) are done on .NET, Java and the screens, and all were clicked through in the browser on `zen36_dev`. Offers live in Inventory; `OfferEngine` is a pure function in C#, Java and TypeScript, and all three run `contracts/offer-cases.json`. A shipment (`proc.shipments`) names its orders, papers, dates and expected costs; receipts and landed costs point to it, and it reminds before the free days end. A transfer may travel: its goods stand in a warehouse of the system (`IN-TRANSIT`, `is_transit`) until arrivals (`inv.arrival`) take them out at the value they left with; `OnTheWay` works out what is left. Stage 3 of docs/INDUSTRY_PLAN.md (the till) has begun: RT-04 is done. Next: PS-01, PS-02, RT-06, RT-09. **From now on every new screen is clicked through on `zen36_dev` before its commit.**
  - Still to try in the browser: a foreign order on `zen36_dev`. It needs US dollar with an approved rate, a supplier in dollars and an account for exchange differences (`Ledger:RealizedFxAccountCode`); **ask the user before adding the account**.
- **Next (from 2026-12-30):** industry stage 1: FD-01 is done (2026-12-30; left over: IN-02, IN-03, RT-02 in part), FD-02 is done for batches and expiry (serial numbers: IN-13), FD-05 (credit control, reserved stock) is done, so stage 1 is finished; stage 2: FD-03 (landed cost, foreign orders into stock) is done; FD-06 (offers) is done; WD-01 (shipments) and WD-02 (goods on the way) are done, so stage 2 is finished; staff contracts, suspension and coming back are done (HR-53 to HR-56). Branding per client (BR-01, BR-02) is done; starter sets per kind of shop (BR-03) are open. Import screen (MG-01) and imports by webhook (MG-09) are done. Data migration rows are now MG-.., because DM-.. is Documents.
- **Date:** 2026-12-15, office PC (can build .NET; no npm, Docker, PostgreSQL or Java).
- **Done:** `STARTING.md` written. First skeleton of everything:
  - contract v0.1;
  - .NET Host, SharedKernel with base classes and automatic audit, Infrastructure.Common, Ledger module,
    InitialLedger migration with DB guards, unit/architecture/integration tests;
  - Java shell; Next.js frontend with BFF; db/postgres scripts; docker-compose; `tools/zen.ps1`.
  - The old "Utils/Common" folder was reviewed, folded into SharedKernel/Auditing (lessons in its README) and deleted.
  - Claude: new skills `/zen-add-entity` and `/zen-add-endpoint`, new `contract-checker` agent, test-runner uses `zen.ps1`.
- **Commits (since 2026-12-29):** Claude commits each finished stage, the user pushes. `references/` is gone (still in the git history).
- **Upgraded to .NET 11** (SDK 11.0.101, EF Core 11.0.1, Npgsql 11.0.0); frontend asks for Next 16.5.1 / React 19.3.1.
- **Schema now plain SQL** (`db/postgres/migrations/<schema>/NNN_*.sql`) run by `SqlMigrator` (both backends follow
  `db/postgres/migrations/README.md`); EF snapshots in `Infrastructure/EfModelHistory` only generate SQL via
  `zen.ps1 migration`; `zen.ps1 test` fails on model/SQL drift; `Zen36.Host migrate` for deployments.
- **2026-12-16: Ledger fiscal periods** built backend-only (contract, FiscalPeriod entity, `/api/v1/ledger/periods` +
  close/reopen, posting + reversal refused in Closed periods with FOR SHARE lock, SQL 003 + 004 guards). 38/38 here;
  integration tests NOT RUN. Rule chosen: dates with **no** period may still post (tighten later if wanted).
  Reopen has no special permission yet (needs auth/roles).
- **2026-12-16: Ledger posting rules** (build only, tests pending): `PostingRule` is an `ApprovableEntity` (maker-checker,
  edits go back to Pending), lines map amount keys (net/tax/gross) to account + side; `/api/v1/ledger/posting-rules`
  (+ approve/reject/return), `POST /api/v1/ledger/journals/by-rule`, `IPostingService.PostByRuleAsync` for other modules.
  SQL `005_add_posting_rules.sql`. 2026-12-18: unit tests PASS; `PostingRuleApiTests` written, NOT RUN (Docker).
- **2026-12-18:** one API prefix (`ApiRoutes.Prefix` + convention; controllers use `ledger/...`); Development-only
  `X-Dev-User` header acts as another user (maker-checker testing).
- **2026-12-18: Ledger tax codes:** `TaxCode` (code upper-case; rate, code and accounts fixed once created: new rate =
  new code + deactivate old; output account Liability, input Asset/Liability; rate 0 needs no accounts),
  `/api/v1/ledger/tax-codes` (+ activate/deactivate/calculate), `ITaxService.CalculateAsync` contract for Sales/Procurement.
  SQL 006 + 007 guards (terms-fixed + no-delete triggers).
- **2026-12-18: approval is configurable per client, per module:** appsettings `Approvals` = `RequiredByDefault` +
  `Modules.<licence code>.Required` + `Modules.<code>.Records.<record>` overrides (record types like `fin.tax_code`,
  `fin.posting_rule`). Not required → `ApplyApprovalPolicy` auto-approves by the maker with a remark. Every new
  approvable entity: add `RecordType` const and call `ApplyApprovalPolicy` after create/edit. Tax codes now maker-checker.
  Since 2026-12-25 each record type can also be switched on the settings screen (over the file).
- **2026-12-18: Ledger currencies + exchange rates:** one base currency (chosen once, never changes, can't be
  deactivated); rate = base units per 1 foreign, one per currency per day, maker-checker per policy (`fin.exchange_rate`);
  lookup = latest Approved rate on or before the date; `IExchangeRateService.ConvertToBaseAsync` for other modules
  (documents must store the rate + rate date they used). SQL 008 + 009 guards. Journals are still base-only: foreign
  amounts on journal lines come with AR/AP. 91/91 unit here. Docker/integration tests: later (user's call).
- **2026-12-18: Accounts receivable v1** (inside Ledger, `fin`): customers (currency + Asset receivable account fixed),
  AR invoices (lines with tax codes, credit limit counts pending too, gap-free `INV-nnnnnn` via `document_counters`,
  posts on approval: Dr receivable / Cr income / Cr tax output in base at the invoice-date rate, stored on the invoice),
  receipts (`RCT-nnnnnn`, allocations re-checked under FOR UPDATE, rest stays as customer credit, realised FX to
  `Ledger:RealizedFxAccountCode`), aging report, `IReceivablesService` for Sales/Education/Healthcare. Policies
  `fin.ar_invoice`, `fin.ar_receipt`. SQL 010 + 011 guards. 100/100 unit here.
  **Not yet (AR v2):** credit notes, void/cancel invoice (reverse journal), edit of Returned invoices (no return endpoint
  for now), allocating customer credit later + its FX, refunds, customer statement, unrealised FX revaluation,
  aging as of a past date (uses current paid amounts).
- **2026-12-18: Accounts payable v1** mirrors AR (generated from the AR code, then the AP differences applied):
  suppliers (Liability payable account), bills `BILL-nnnnnn` with the supplier's own invoice number unique per supplier
  (blocks double booking), post on approval Dr expense + input tax / Cr payable; payments `PAY-nnnnnn` Dr payable at
  each bill's rate / Cr bank, realised FX (positive difference = loss); AP aging; `IPayablesService` for Procurement.
  AR and AP share `SettlementPosting` + `AllocationSpec(DocumentId, Amount)`. Policies `fin.ap_bill`, `fin.ap_payment`.
  SQL 012 + 013 guards. 106/106 unit here.
  **Not yet (AP v2):** debit notes, void bill, withholding tax (VAT/income tax, Kenya), payment runs/batches, applying
  supplier advances later, supplier bank details (sensitive: encrypt + approval), 3-way match (comes with Procurement).
  AR + AP are near-copies: if a third ledger-like document appears, extract the shared invoice/settlement base.
- **2026-12-18: Cash and bank v1:** bank accounts (base currency only for now, one per Asset GL, only last 4 digits of
  the real number), bank entries `BNK-nnnnnn` (Receipt / Payment / Transfer, policy `fin.bank_entry`, post on approval),
  statement lines (JSON import), match/unmatch, auto-match (same signed amount within 3 days, only when exactly one
  candidate each way), reconciliation (book vs statement + unmatched both sides, difference 0 when reconciled).
  SQL 014 + 015 guards. 114/114 unit here.
  **Not yet:** foreign-currency bank accounts (journal lines need foreign amounts), CSV/MT940/CAMT import + duplicate
  import detection, many-to-one matching, saved reconciliation sign-off per period, cheque register.
- **2026-12-18: Budgets v1:** `ledger/budgets`: monthly amounts per GL account over 1-24 months from the 1st of a month
  (base currency; per line amounts or a total spread evenly), policy `fin.budget` (edit re-pends), vs-actual report
  (actuals in each account's natural direction, variance = budget - actual), `Contracts/IBudgetService.AvailableAsync`
  for Procurement/HR (approved budgets only). SQL 016 + 017 guards. 122/122 unit here.
  **Not yet:** budget per cost centre/department (needs dimensions on journal lines), commitments (open POs) in
  available, hard control (refuse postings over budget), copy from last year's actuals, budget versions/locking by period.
- **2026-12-18: Financial reports + year-end close:** `ledger/reports/trial-balance`, `profit-and-loss`, `balance-sheet`
  (pure builders in `Domain/FinancialStatements.cs`); `ledger/year-end-close` (+ `/preview`) posts one journal
  (source `fin.year_end`, ref `YE-yyyy-MM-dd`) zeroing income/expense into `Ledger:RetainedEarningsAccountCode`
  (must be set, active Equity). The P&L leaves year-end journals out. No schema change. 127/127 unit here.
  **Not yet:** comparatives (last year, budget), account groups/subtotals (needs an account hierarchy), cash-flow
  statement, export (rpt module), finance-admin permission on year-end close.
- **fin catalogue in plan.md is now covered (v1).**
- **2026-12-18: Fixed assets module (`fa`)**, the first module outside Ledger: `Zen36.Modules.FixedAssets`, schema `fa`
  (SQL in `db/postgres/migrations/fa`), licence code `fa`, routes `fa/...`. Categories (method, terms, 4 GL accounts
  checked through new `Ledger.Contracts.IChartOfAccounts`), assets `FA-` (straight line / reducing balance, full month
  from the acquisition month, take-on with opening depreciation), monthly depreciation runs `DEP-yyyy-MM` (catch-up,
  month by month, one open run or disposal at a time via advisory lock), disposals `DSP-` (gain/loss), policies
  `fa.asset`, `fa.depreciation_run`, `fa.disposal`. **Cross-module posting pattern (copy for HR, Procurement...):**
  lock the document, `IPostingService.PostAsync` with `IdempotencyKey` `fa:<recordType>:<id>` (new ledger column,
  SQL 018), then mark posted + apply effects; a ledger refusal is kept as `postingError` and `/post` retries. This is
  the outbox-free stand-in until the event bus exists. 150/150 (incl. 7 FA service tests with fakes) unit here.
  **2026-12-19 added:** adjustments `ADJ-` (addition / revaluation / impairment, policy `fa.adjustment`; straight line
  re-spreads what is left over the remaining life from the adjustment month via `rebase_month`), location transfers
  with history (`fa.transfers`). SQL 003 + 004 (004 replaces the posted-asset trigger: cost may rise only with a rebase).
  **Not yet:** pro-rata (daily) depreciation, tax book, partial disposal, sale via AR invoice, capitalising from a
  supplier bill or stock issue, maintenance, asset tags/barcodes, attachments (edms).
- **2026-12-19: Inventory module (`inv`)**: `Zen36.Modules.Inventory`, schema `inv`, routes `inv/...`. Items (accounts
  on the item: inventory Asset, adjustment Income/Expense; changeable only without stock), warehouses, stock documents
  `SR-` receipt / `SI-` issue / `ST-` transfer / `SC-` count (policies `inv.receipt|issue|transfer|count`). Weighted
  average per item per warehouse, no negative stock, posting in date order per item+warehouse. Values are worked out
  at posting (`StockPlan`, changes nothing until the ledger accepts), one module-wide advisory lock for posting.
  Transfers and zero-difference counts post with no journal (`posted_at` set, `journal_id` null). Stock card
  (`stock_moves`), balances/valuation and reorder list endpoints. Same poster pattern, key `inv:<recordType>:<id>`.
  **Not yet:** FIFO, item groups with default accounts, units conversion, serial/batch, reservations, landed cost,
  receipts from purchase orders (proc), issues from sales (sales).
- **2026-12-19: Procurement module (`proc`)**: `Zen36.Modules.Procurement`, schema `proc`, routes `proc/...`, depends on
  `fin` + `inv` (Contracts only). Purchase orders `PO-` (stock lines: inventory item + warehouse, base-currency supplier
  only; service lines: Expense/Asset account; tax code per line; policy `proc.purchase_order`; close / cancel), goods
  receipts `GRN-` (policy `proc.goods_receipt`, one open per order; stock lines → `Inventory.Contracts.IStockReceiving`
  at the order price, Dr inventory / Cr GRNI `Procurement:GoodsReceivedNotInvoicedAccountCode`, idempotent on
  `inv.stock_documents.source_key` = `proc:grn:<id>`; refusal kept as postingError, `/post` retries), supplier invoices
  `PI-` (3-way match: qty ≤ received − invoiced, price = order price) booked as AP bills through `IPayablesService`
  (reference = PI number; a bill left by a lost save is found again with `FindBillAsync`); finance approves the bill.
  New contracts: `IPayablesService.GetSupplierAsync/FindBillAsync`, `Inventory.Contracts.IInventoryCatalog/IStockReceiving`.
- **2026-12-19: Sales module (`sales`)**: `Zen36.Modules.Sales`, schema `sales`, routes `sales/...`, depends on `fin` +
  `inv` (Contracts only). Sales orders `SO-` (every line an Income account; stock lines also item + warehouse; any
  customer currency; policy `sales.sales_order`; close / cancel), deliveries `DN-` (policy `sales.delivery`, one open
  per order; stock lines → `Inventory.Contracts.IStockIssuing` at inventory cost, Dr `Sales:CostOfSalesAccountCode` /
  Cr inventory, idempotent on `source_key` = `sales:dn:<id>`; not enough stock is kept as postingError, `/post`
  retries), sales invoices `SIV-` (delivered − invoiced, always at the order price) booked as AR invoices through
  `IReceivablesService` (reference = SIV number, found again with `FindInvoiceAsync` after a lost save).
  New contracts: `IReceivablesService.GetCustomerAsync/FindInvoiceAsync`, `Inventory.Contracts.IStockIssuing`.
- **2026-12-19: HR and payroll module (`hr`)**: `Zen36.Modules.Hr`, schema `hr`, routes `hr/...`, depends on `fin`
  (Contracts only). Employees (monthly basic, hire/exit dates, own pay items), pay items (Earning / Deduction /
  EmployerCost; Fixed, Percent or Bands; basis Basic, Gross or Taxable; cap, relief, pre-tax, `appliesToAll` for
  statutory) with rate versions by effective date (statutory rules are data, never code), payroll runs `PAY-` (one per
  month, rejected frees it; payslips calculated and frozen; policy `hr.payroll_run`; one journal dated the period end:
  Dr `Hr:SalariesExpenseAccountCode` + item expense accounts, Cr item liabilities + `Hr:NetPayAccountCode`; ledger
  refusal kept, `/post` retries; preview endpoint).
- **2026-12-19: EDMS module (`edms`)**: `Zen36.Modules.Edms`, schema `edms`, routes `edms/...`, no module
  dependencies. Folders (path), documents `DOC-` (title, category, tags, retention, legal hold, archive), immutable
  versions stored by SHA-256 under `Edms:StoragePath` (`FileSystemContentStore`: streamed to temp while hashing, moved
  into `<root>/ab/cd/<sha>`, identical files stored once; `MaxFileMegabytes`, allowed/blocked extensions), links to any
  module's record. Other modules use `Edms.Contracts.IDocumentAttachments` (list / link). Nothing is deleted;
  archive refused under legal hold or retention; retention only extends.
- **2026-12-19: Legal module (`legal`)**: `Zen36.Modules.Legal`, schema `legal`, routes `legal/...`, uses
  `Ledger.Contracts` only. Contracts register `LC-` (approval policy `legal.contract`, value/currency, notice days, auto-renew
  term, renewal history, terminate), cases `CASE-` (forum, court ref, our role, counsel, exposure, events with next action,
  close with outcome), compliance obligations `OBL-` (frequency, rolls forward on completion, late flag, evidence ref),
  legal fees `FEE-` booked as AP bills (reference = FEE number, relink after a lost save; expense account defaults to
  `Legal:FeesExpenseAccountCode`), `GET legal/reminders` (contract notice dates, obligations, case actions; overdue flag).
  002 triggers: no deletes, history rows frozen, closed contracts/cases unchanged, contract end date only extends.
- **2026-12-21: CRM module (`crm`)**: `Zen36.Modules.Crm`, schema `crm`, routes `crm/...`, no other module needed.
  Accounts (name unique, case ignored; `customerCode` to link an AR customer), contacts, leads `LEAD-` (qualify,
  disqualify, convert in one transaction to existing/new account + contact + optional opportunity), opportunities `OPP-`
  (stage moves with history, default probability 10/25/50/75, win/lose, weighted amount), `GET crm/opportunities/pipeline`
  (by stage and currency), activities (call/meeting/email/task/note on one lead, account or opportunity; overdue flag),
  tickets `TKT-` (resolve-by from `Crm:<Priority>ResolveHours`, assign, comments incl. internal, resolve, reopen, close).
  002 triggers: no deletes, stage history and comments frozen, closed leads/opportunities/tickets and done activities unchanged.
- **2026-12-21: POS module (`pos`)**: `Zen36.Modules.Pos`, schema `pos`, routes `pos/...`, uses `Ledger.Contracts`
  (`IPostingService`, `IChartOfAccounts`, `ITaxService`) and `Inventory.Contracts` (`IInventoryCatalog`, `IStockIssuing`).
  Payment methods (cash lands in the till's cash account, others in their own Asset account), tills (warehouse + cash
  account), shifts `SHIFT-` (one open per till; X totals; cash-up: expected = float + cash taken - change, variance),
  sales `RCPT-` (tax-inclusive prices, tax split per line, change only from cash, `clientReference` makes offline resync
  safe, void only while the shift is open). Close posts ONE journal (Dr drawer cash and payment accounts, Cr revenue and
  output tax, Dr/Cr cash over/short) and ONE stock issue at cost, both keyed `pos:shift:<id>`; `POST shifts/{id}/post`
  retries only what is missing. Accounts in `Pos:RevenueAccountCode`, `CostOfSalesAccountCode`, `CashOverShortAccountCode`.
  002 triggers: no deletes, sale lines/payments frozen, sales only Completed->Voided while open, closed shift cash-up fixed.
- **2026-12-21: Identity and access (`core`, schema `iam`, always on)**: `Zen36.Modules.Identity`, routes `iam/...`.
  Each module lists its permissions (`IModule.Permissions` = `modules/<code>.json`); tokens and roles only ever hold
  permissions of switched-on modules (`"*"` = all of them). `Auth:Mode` Internal: own login (PBKDF2-SHA256, lockout after
  `Iam:MaxFailedLogins`, password length/history/expiry, forced change on first sign-in), RS256 access token (15 min) +
  rotating refresh token (reuse revokes the family), public key at `/.well-known/jwks.json` so split-out services verify
  alone. External: any OIDC provider, permissions still from ZEN36 roles. Users and roles maker-checker (proposed rows sit
  beside approved ones until approval). `POST iam/bootstrap` makes the first ADMIN once (`Iam:BootstrapToken`).
  Every endpoint needs a signed-in user; `[RequirePermission]` on iam endpoints only so far. Security event log.
- **2026-12-21: Reporting (`rpt`)**: `Zen36.Modules.Reporting`, schema `rpt`, routes `rpt/...`. Modules declare reports
  with `IReportSource` (SharedKernel, so no module references rpt); a switched-off module has no reports. Ledger declares
  trial balance, P&L, balance sheet (`fin.reports.view`, new). Preview (JSON, capped), export via engines (CSV with
  formula-injection guard, printable HTML) stored as write-once runs + files with SHA-256; schedules (UTC daily/weekly/
  monthly, date tokens) claimed once per slot across hosts, run for the owner with the owner's current permissions.
- **2026-12-21: IAM additions** (user request): supervision per role per module (role entry `supervised:<module>` puts
  holders' records through a checker even when that module's Approvals config is off; adds checks, never removes them),
  password strength flags, history default 3 (`Iam:PasswordHistory`), never-expiring password per user (needs
  core.users.approve, not on yourself), `Iam:IdleTimeoutMinutes` 30 and `Iam:SessionMaxHours` 12. Lockout after
  `Iam:MaxFailedLogins` with admin-only unlock was already there.
- **2026-12-21: Organisation and branch scope (core)**: org units in `iam` (one company, branches, departments; codes
  fixed, switch off instead of delete), per-user scope (no rows = every unit; a unit includes everything under it) carried
  as `org_unit` claims; `ICurrentUser.OrgUnits` / `CanSeeOrgUnit`; `Identity.Contracts.IOrganisation` for other modules.
  Mechanism only: no module filters by branch yet (see pending). Branches are a per-client switch, `Iam:Branches`
  (default false = one site: no branch units, no user scope, no `org_unit` claims; saved scope ignored, not deleted;
  departments work either way).
- **2026-12-21: Education pack (`edu`)**: `Zen36.Modules.Education`, schema `edu`, routes `edu/...`, uses `Ledger.Contracts`
  (new `ICustomerDirectory.EnsureCustomerAsync` for one AR account per student). Setup (terms, grades + streams, subjects,
  teachers per stream/subject/year, grading scales), students + enrolment per year + promotion, fee structures and a
  per-student billing run, exams with teacher-only marks entry and publish lock, combinations per term or year, results
  with positions in stream and grade (`ResultsEngine`, `Education:RankBy` Mean/Total/Points), slips, 7 reports.
  Then teacher-on-duty rosters and boarding (dormitories, beds per term, boarders-only fee lines, roll-over, exeats), 2 more reports.
  Then class timetables: generated or built by hand (add/remove/move with clash checks, fill the rest), publish, views per
  teacher (`mine`), stream, grade, subject department or slot, and cover for teachers away (user requests 2026-12-21).
  Then (2026-12-22) school gaps: optional fee items (bus/van routes, lunch) with opt-ins, bursaries and discounts, top-up
  invoices for lines owed after billing (late boarders, new opt-ins), fee slabs per grade range and copy term with %,
  fee statement per student; daily class registers, term attendance summary and report.
- **Tax module (`tax`, 2026-12-22):** Kenya compliance beside `fin`: obligations and filing calendar, VAT returns from
  posted AR/AP via `Ledger.Contracts.ITaxRegister`, withholding certificates (WHT/WH VAT returns), manual returns
  (PAYE, NSSF, SHIF, AHL, TOT) until payroll feeds them, file/pay tracking, eTIMS queue (Off/Simulate), iTax-shaped schedules.
- **Hospital pack (`hms`, 2026-12-22):** patients and covers, appointments, visits and queue, triage/notes/ICD-10, orders,
  lab results with verification, pharmacy from inventory, wards and bed days, billing split patient/payer via AR, claims, 5 reports.
- **Projects (`prj`, 2026-12-22):** tasks with budgets, team rates, timesheets with approval, costs (manual + `IProjectCosting`),
  T&M and milestone billing via AR, 4 reports.
- **Banking pack (`bnk`, 2026-12-22):** link to an independent core banking system: staff access from HR (joiners, movers, leavers)
  with maker-checker and a gateway (Off/Simulate), maps for branches/roles/GL, daily GL totals posted, 4 audit reports. PostgreSQL DBs `zen36_dev` and `zen36_test` created by the user (connection strings pending).
- **Verified here:** `zen.ps1 build` 0 warnings; `zen.ps1 test` 324/324 (2026-12-22; fakes-based service tests for fa, inv, proc, sales, hr, edms, legal, crm, pos, iam, rpt, edu, tax, hms, prj and bnk); migration generator dry run OK.
- **Untested:** SqlMigrator on real PostgreSQL, integration tests, running against PostgreSQL, the whole frontend, the Java shell. See `docs/TEST_LOG.md` open checks.
- **Next step:** on a full dev PC run the `STARTING.md` runbook and fill in `docs/TEST_LOG.md`.
- **Open questions:** plan.md §14 (UI kit, hosting; auth now decided in code: own identity + optional external OIDC, plan.md not updated). Must every posting date sit in an Open period?

**Notifications (2026-12-28).** `iam/012`; endpoints `iam/notifications` (own data, being signed in is enough). Every 10 s: changes, then mail; every hour: dates. The bell stops asking after 5 minutes without input, else no session would ever end for idleness. `Mail:OnlyTo` (trial): only those addresses get real mail, everything else goes to `Mail:PickupFolder`; on the office PC it is set to the user's own address. Tests blank the mail settings of the PC.

**Credit and debit notes (2026-12-28, `ledger/023`-`024`).** One design for both sides (`TradeSide`): `CN-`/`DBN-` with or without an invoice or bill, maker-checker. A note for an invoice posts at that invoice's rate, settles what is still owed, the rest is credit. An invoice is cancelled with a note for all of it: there is no other void. Credit left from a note, receipt or payment is used for other documents at once (no approval: no money moves; only an exchange difference is posted, `Ledger:RealizedFxAccountCode`) or refunded (`RFC-`/`RFS-`, maker-checker). Lock order: record, source, documents. `amountPaid` of an invoice counts what notes settled; `amountCredited` is the total of its notes. VAT figures have notes as amounts below 0; the eTIMS queue skips them.

**Returns (2026-12-29, `ledger/025`, `sales/005`-`006`, `proc/005`-`006`).** From a customer (`SRT-`, `sales/returns`, policy `sales.return`)
against a delivery; to a supplier (`PRT-`, `proc/returns`, policy `proc.return`) against a goods receipt. With an invoice chosen: a credit or
debit note through `ITradeNoteBooking` (finance approves it; whoever approved the return counts as its maker, so it needs another person; the
note cannot be corrected). Without one: `returned` on the order line, which is then not invoiced and closes the order. Stock: `IStockTakeBack`
puts goods back at the cost they left with (or not at all: "cannot be sold again"); `IStockSendBack` takes them out at average cost, clears GRNI
at the order price, the difference goes to the item's adjustment account. Refusals (bill or invoice not approved, too little stock) are kept,
"Post again" does nothing twice. Permissions: those of deliveries and receipts. Shared form: `components/orders/return-entry.tsx`.

**Payroll taxes (2026-12-29, `hr/008`).** A pay item says which return it goes on (`PayrollTax`), whatever its code; "Add Kenyan deductions" adds what is
missing with dated rates. Rates have a minimum (SHIF) and a new way "Flat" (NITA per head). `PayrollReturnsService` reads the frozen payslips of approved runs of
the month the pay is for: totals, schedules, what is missing, P9. An item's mark counts for past months too. Tax asks through
`SharedKernel/Payroll/IPayrollTaxSource`, not through HR, as a client may have one without the other. Only what was not returned stops at two thirds of
the gross (`Hr:LimitDeductions`, on); agreed deductions are never cut.
Rates checked on 2026-12-29: PAYE bands, relief 2,400 and the levy (KRA PAYE guide), NSSF year 4 from Feb 2026, 6% up to 108,000 (NSSF notice), SHIF 2.75% min 300 (SHA site),
NITA 50 (KRA notice, seen through search only). Not confirmed at the source: that the Finance Act 2026 left PAYE alone (third-party guides), KRA's P10 columns (S24's order used),
whether "two thirds" is of basic or of all wages. Watch: Feb 2027 NSSF year 5; a Treasury bill to change the first PAYE band.

**Quotes and price lists (2026-12-29, `sales/007`-`008`).** Quote `QUO-` (policy `sales.quote`), also for someone who is not a customer yet; outcome open, ordered or
declined, expired by date. "Make order" copies it with prices as quoted; the quote opens again when that order is rejected or cancelled. Price lists: a price has a first
day and a quantity it starts at, one list is the default; a customer can have another list and a percentage off. A line keeps list price, discount and the price
after it; a price below the agreed one shows "Usually ..." to the approver, it is not refused. Prices: `sales.prices.edit`; quotes use the permissions of orders.
Forms read `GET sales/choices` (names only, through contracts), so a seller needs no ledger or inventory permission.

**Waiting for approval (2026-12-29).** One list over all modules: `GET iam/approvals` (`?mine=true`: what I entered and others decide on), screen `/approvals`, a card
on the home page. `WaitingApprovals` (Infrastructure.Common) reads the pending records themselves through each module's `ApprovalNotices`, so it is right at once and has
records from before notifications. A new kind of record: give its `ApprovalNotice` `about`, `amount` and, when a pending one can be over (cancelled leave), `waits`.
Approval that is not an `ApprovableEntity` (project time, core banking access) registers an `IWaitingSource`. The decision is made on the record's own screen.

## Progress score (72 / 100 on 2026-12-31)

Changed 2026-12-31, 71 to 72: Procurement 72 to 75 (landed cost, foreign orders, shipments), Sales 74 to 76 (credit control, reserved stock, offers), Point of sale 69 to 71 (offers at the till), Inventory 78 to 79 (batches, goods on the way), HR 77 to 78 (staff contracts, suspension, coming back). All built on both backends; a foreign order was not tried in the browser.
Changed 2026-12-30, later: Inventory 68 to 72 and Point of sale 65 to 69 (groups, packs, barcodes, fixed prices built on both backends and tried).
Changed 2026-12-30: Point of sale 62 to 65 (receipts reach the VAT return and the eTIMS queue, safe scanning, blind cash-up), Operations 45 to 48 (lists from Excel and from other systems). The average moved by less than one point: the faults were found by reading, and the score had not known of them.

Changed 2026-12-29, 70 to 71: Operations 35 to 45 (deployment guide, backup and restore tried once, checks on GitHub written, client register with a settings file; still no server and no alerts), Healthcare 60 to 62 and Projects 72 to 74 (a rejected invoice can be billed again; days follow the company's time zone).
Changed 2026-12-29: Sales 65 to 74 (quotes, price lists, customer prices, line discounts built and tried), Screens 84 to 85 (waiting for approval); the total stays 70.
Changed 2026-12-29, 69 to 70: HR 70 to 77 (Kenyan deductions, returns and P9 built and tried), Tax 60 to 64 (payroll taxes start from payroll).

Scored with the rules of S24 (`S24/PROGRESS.md` 5.2): plain average, no weights; built but only unit-tested stays under 80; nothing passes 85 before a
full month is walked end to end; a missing basic counts however much else is built; what waits for an outside party (KRA, insurers, core banking, mail or SMS
provider, accountant, server) is not done; a change of score names its reason and date. .NET and frontend together; Java (18 of 18 modules) is not in it.
Judged from the open list below, the test suites and the browser trials, not from a fresh review of the code.

| Area | Score | What holds it down |
|---|---|---|
| Ledger, periods, budgets, year-end | 78% | no comparison with last year or budget, no cash-flow statement, no cost centres |
| Receivables and payables | 78% | no withholding tax on payments, no payment runs |
| Cash and bank | 75% | foreign-currency bank accounts; one statement line to several entries |
| Fixed assets | 75% | part-month depreciation, partial disposal, maintenance |
| Inventory | 79% | basics missing: buying in packs, serial numbers |
| Procurement | 75% | no requisitions or quotations from suppliers; no price tolerance |
| Sales | 76% | no deposits or pro-forma |
| Point of sale | 71% | one oversold item holds back the shift's stock (RT-03), no refund after cash-up, no offline tills |
| HR, leave, attendance, payroll | 78% | no bank file, loans or KRA upload files; an accountant has not checked a month |
| Tax | 64% | live eTIMS and iTax files (outside: KRA) |
| CRM | 68% | correcting details, customer or order from a won deal |
| Documents (EDMS) | 70% | no permission per folder; most modules cannot attach yet |
| Legal | 75% | templates, amendments |
| Projects | 74% | costs from other modules not fed in |
| Healthcare | 62% | insurer/SHA claims (outside), drug charts, theatre, deposits |
| Education | 70% | bulk report cards, parents' access, fee balances |
| Bank back-office | 62% | no adapter for a real core banking system (outside) |
| Staff tickets | 80% | search in text, teams |
| Reporting | 65% | most modules have no reports in the catalogue; no delivery by mail |
| Users, sign-in, settings | 75% | basics missing: forgot password, two-step sign-in, changing a user's e-mail |
| Printing, mail, notifications | 72% | never sent through a real mail server; no SMS |
| Screens and use | 85% | no drafts after a reload; no month walked end to end |
| Testing and quality | 72% | no scripted browser tests, checks on GitHub written but not run, no month walked end to end, no load test |
| Operations | 48% | no server, no alerts; opening balances of an old system cannot be brought in yet; restore tried once on this PC only |

- **2026-12-29: education on Java** (705 of 705 routes), the last module, with its eleven reports. Each student is billed in a transaction of their own together with the invoice; an invoice the ledger already has under the same reference is recorded, not raised again. The timetable generator follows the same rules as .NET's, but the week it makes from the same seed is not promised to be the same week. What is left for Java is in the Gap register (Java column).
- **2026-12-29: healthcare on Java** (622 of 705 routes), with its five reports. A change to a visit, an order or a bill locks the visit first, so two people at once cannot bill it twice or take the same bed. The clinical part of a visit is left out for those without `hms.clinical` or `hms.triage`, as in .NET. Next: `edu`, the last module.
- **2026-12-29: reporting on Java** (577 of 705 routes). The 16 reports of finance, tax, projects, banking and staff tickets give the same rows, totals and notes as .NET on `zen36_dev`. A module there declares reports with a `ReportSource` bean (`infrastructure/reports`). Schedules run with what their owner may see at that moment (`UserDirectory.rightsOf`). Next: `hms`, then `edu`, each with its own reports.
- **2026-12-29: documents on Java** (566 of 705 routes). Every document answer on `zen36_dev` is the same as .NET's, and the files lie in the same places by their SHA-256. New for all modules there: `FileAnswer` (a kept file as an answer) and lists of words in the audit log. Found on the way and fixed in .NET: searching documents by tag answered 500. Next: `rpt`, so that healthcare and education can bring their reports with them.
- **2026-12-29: staff tickets on Java** (553 of 705 routes). Every ticket answer on `zen36_dev` is the same as .NET's; the files lie in the same places. New for all modules there: `Notices` (news from a module's own log), `SoftDeletableEntity`, uploads up to 100 MB that are only read after the permission check. The ranking as a report waits for `rpt` (OP-07). Next: `edms`.
- **2026-12-29: legal on Java** (532 of 705 routes). Every legal answer on `zen36_dev` is the same as .NET's. Next: `desk`.
- **2026-12-29: banking on Java** (510 of 705 routes). Every banking answer on `zen36_dev` is the same as .NET's. The journal and the day of GL totals are saved together there (BK-01). Next: `legal`.
- **2026-12-29: projects on Java** (486 of 705 routes). Every projects answer on `zen36_dev` is the same as .NET's. Next: `bnk`.
- **2026-12-29: CRM on Java** (459 of 705 routes). Every CRM answer on `zen36_dev` is the same as .NET's. Next: `prj`.
- **2026-12-29: HR and payroll on Java** (424 of 705 routes). Clock codes, device keys and PINs are hashed exactly as in .NET, so either backend reads the
  same tables. Comparing with .NET found two things the tests could not, both fixed for every Java module in `application.yml`: a time of day was stored three
  hours off, and a yes/no or number left out of a request was refused. Next: `crm`.
- **2026-12-29: point of sale on Java** (348 of 705 routes). Closing a shift is two steps, each saved by itself: the count, then the posting; what the
  ledger or inventory refuses stays on the shift. Next: `hr`.
- **2026-12-29: sales on Java** (332 of 705 routes). `StockMovements.Moved.numberOrRefusal()` is shared by every module that moves stock. A `/post`
  that is refused again answers 422, after the refusal is kept. Next: `pos`.
- **2026-12-29: procurement on Java** (291 of 705 routes). `ApprovableEntity` documents that move stock extend `PostableEntity`
  (`infrastructure/auditing`): a refusal by inventory or the ledger is kept on the record and `/post` tries again. Next: `sales`.
- **2026-12-29: inventory on Java** (267 of 705 routes; `fin`, `iam`, `fa`, `tax`, `inv`). For the next modules: `inventory.contracts` is `InventoryCatalog`
  (look things up) and `StockMovements` (receive, issue, take back, send back); `ledger.contracts.AccountChecks` checks account codes with the module's own
  errors. A posting holds one database connection per step that commits by itself: Java runs 30 requests at once on 64 connections (`application.yml`), do
  not raise one without the other. Next: `proc`, `sales`.
- **2026-12-29: fixed assets and tax on Java** (248 of 705 routes; `fin`, `iam`, `fa`, `tax`). A module that is not in
  `zen36.licensing.enabled-modules` is not loaded at all (no routes, tables, settings): a new module package needs its line in
  `infrastructure/modularity/SwitchedOn.java`, or the server does not start.
  With the dev header `X-Dev-User` every permission is granted on both backends: never use it to try a refusal on `zen36_dev`.
- **2026-12-29: Java level with .NET for `fin` and `iam`** (191 of 705 routes), tried with the same screens on `zen36_dev`:
  the frontend works on it unchanged. Next: the other modules in dependency order (tax, fixed assets, inventory, procurement,
  sales, ...). A good check after each: ask both backends the same GETs on the same database and compare field by field.

## Gap register (what is not built, per module and stack)

The one list of gaps (since 2026-12-29; it replaced "Pending (not done)"). How to keep it:
- One row per gap, with an ID that never changes and is never used again. New gap: next number of its module, in all the stacks it concerns, as soon as it is found.
- Columns are the stacks. `open` = not there; `part` = partly, the text says what is missing; `done 2026-12-29` = built and tested on that stack; `–` = nothing to do on that stack.
- Fixed on one stack: change only that stack's cell. A row goes to the bottom list "Closed" only when no cell is `open` or `part`.
- A module that is not on Java yet has all its Java cells `open`, and row `-00` stands for porting what .NET has. When it is ported, set `-00` to done and look at each row again.
- Compare routes and fields with the contract, not from memory: every path in `contracts/openapi.yaml`, then every field of its answers.

**Ledger (fin)** · Java: 139 of 139 routes

| ID | Gap | .NET | Frontend | Java |
|---|---|---|---|---|
| GL-01 | Read in the code, not proven: two reversals of one journal at the same moment can both post (`JournalService.ReverseAsync` does not lock the original) | open | – | – |
| GL-02 | Reports: open an account's journals, print and export | – | open | – |
| GL-03 | Comparatives (last year, budget) | open | open | open |
| GL-04 | Account groups/subtotals | open | open | open |
| GL-05 | Cash-flow statement | open | open | open |
| GL-06 | Budget per cost centre/department (needs dimensions on journal lines) | open | open | open |
| GL-07 | Export (rpt module) | open | open | open |
| GL-08 | Export, print, running balance per account (account statement) | open | open | open |
| GL-09 | Search on description has no text index yet (slow on millions) | open | – | open |
| GL-10 | Finance-admin permission on year-end close | open | open | open |
| GL-11 | Year-end: `Ledger:RetainedEarningsAccountCode` is empty by default and the demo data has no such account | open | – | open |
| GL-12 | Start-up on a domain PC can fail with "The operation has timed out" (Npgsql tries GSS first); works with `;Gss Encryption Mode=Disable` in the local connection string. Decide whether to make it the default | open | – | – |

**Budgets (fin)** · Java: with the ledger

| ID | Gap | .NET | Frontend | Java |
|---|---|---|---|---|
| BU-01 | Commitments (open POs) in available | open | open | open |
| BU-02 | Hard control over budget | open | open | open |
| BU-03 | Copy from last year | open | open | open |
| BU-04 | Versions/locking | open | open | open |

**Receivables (fin)** · Java: with the ledger

| ID | Gap | .NET | Frontend | Java |
|---|---|---|---|---|
| AR-01 | Undo a use of credit | open | open | open |
| AR-02 | A refund out of several credits at once | open | open | open |
| AR-03 | Credit notes to eTIMS (KRA wants them) | open | open | open |
| AR-04 | A part used in foreign currency may leave a cent on the control account | open | – | open |
| AR-05 | Aging and the credit limit look at unpaid invoices only, credit that is left is not taken off (it is on the customer's page) | open | open | open |
| AR-06 | Notes and refunds are not wired into school fees, hospital, projects and POS: their invoices can be credited in receivables, but the module does not hear of it | open | – | open |
| AR-07 | Unrealised FX revaluation | open | open | open |
| AR-08 | Aging as of a past date | open | open | open |
| AR-09 | Receipts and payments: `bankAccountCode` is really a GL account code; accept a bank account code (resolve to its GL account) and rename | open | open | open |
| AR-10 | Invoice and receipt lists stop at the newest 1000 (page them on the server like journals) | open | open | open |
| AR-11 | Amounts in backend messages show 4 decimals ("50000.0000") | open | – | open |

**Payables (fin)** · Java: with the ledger

| ID | Gap | .NET | Frontend | Java |
|---|---|---|---|---|
| AP-01 | A supplier's credit note number used twice is not refused | open | – | open |
| AP-02 | Withholding tax (VAT / income tax, Kenya) | open | open | open |
| AP-03 | Payment runs/batches | open | open | open |
| AP-04 | Supplier bank details (sensitive: encrypt + approval) | open | open | open |
| AP-05 | Attach the supplier's invoice, send a payment advice | open | open | open |
| AP-06 | Bill and payment lists stop at the newest 1000 | open | open | open |
| AP-07 | A rejected bill still blocks its supplier invoice number | open | – | open |
| AP-08 | Extract a shared invoice/settlement base if a third AR/AP-like document appears | open | – | open |

**Cash and bank (fin)** · Java: with the ledger

| ID | Gap | .NET | Frontend | Java |
|---|---|---|---|---|
| CB-01 | Foreign-currency bank accounts | open | open | open |
| CB-02 | MT940/CAMT/Excel statement files | open | open | open |
| CB-03 | The backend does not refuse a repeated statement import (the screen leaves repeats out) | open | – | open |
| CB-04 | One statement line to several journal lines and the other way round | open | open | open |
| CB-05 | Reconciliation sign-off per period | open | open | open |
| CB-06 | Cheque register | open | open | open |
| CB-07 | Lists stop at the newest 1000 | open | open | open |

**Fixed assets (fa)** · Java: 37 of 37 routes

| ID | Gap | .NET | Frontend | Java |
|---|---|---|---|---|
| FA-00 | The module itself: what .NET has today | done | done | done 2026-12-29 |
| FA-01 | Part-month (pro-rata) depreciation | open | open | open |
| FA-02 | Separate tax depreciation book | open | open | open |
| FA-03 | Partial disposal | open | open | open |
| FA-04 | Maintenance | open | open | open |
| FA-05 | Create an asset from a supplier bill or a stock issue (Purchasing v1 now exists: add a PO line kind "asset") | open | open | open |
| FA-06 | Sale of an asset through a customer invoice | open | open | open |
| FA-07 | Revaluation down against an existing reserve | open | open | open |
| FA-08 | Impairment reversal | open | open | open |
| FA-09 | Asset tags/barcodes | open | open | open |
| FA-10 | Print or export of the register | – | open | – |
| FA-11 | A waiting run, change or disposal can only be rejected, not corrected | open | open | open |
| FA-12 | The "Changes in value" tab reads all disposals and adjustments | – | open | – |

**Inventory (inv)** · Java: 19 of 19 routes

| ID | Gap | .NET | Frontend | Java |
|---|---|---|---|---|
| IN-00 | The module itself: what .NET has today | done | done | done 2026-12-29 |
| IN-01 | FIFO valuation (weighted average only now) | open | open | open |
| IN-02 | Item groups (done); default accounts per group, so a new item needs only its group | part: groups done 2026-12-30 | part: groups done 2026-12-30 | part: groups done 2026-12-30 |
| IN-03 | Packs of an item (crate of 24) at the till (done); buying, receiving, issuing and counting in packs | part: till done 2026-12-30 | part: till done 2026-12-30 | part: till done 2026-12-30 |
| IN-04 | Batches with expiry dates: first expired goes out first, expired stock never by itself, trace from supplier to customer (`inv/008`-`009`, `proc/007`-`008`) | done 2026-12-30 | done 2026-12-30 | done 2026-12-30 |
| IN-05 | Landed cost: in Procurement, over goods receipts (`inv/010`-`011`, `proc/009`-`010`) | done 2026-12-30 | done 2026-12-30 | done 2026-12-30 |
| IN-13 | Serial numbers: one number per piece (phones, machines), with warranty and who has it | open | open | open |
| IN-14 | Switch an item that has stock to batches (today its stock must be counted down to nothing first), and correct a wrong expiry date (today: count that batch out and in under another number) | open | open | open |
| IN-15 | Choose the batch on a delivery, a return and at the till (today: first to expire goes, a return goes back to the batches it left from). A sale at the till is not traced to a customer | open | open | open |
| IN-16 | Goods on the way (WD-02), left over: correct an arrival that waits (today: reject it and enter it again); a reminder when goods are on the way too long | open | open | open |
| IN-06 | Posting uses one module-wide lock: revisit (per-item locks) if volume grows | open | – | open |
| IN-07 | Print a count sheet or document, make a purchase order from the reorder list with its items filled in, search beyond the newest 500 documents, item categories, barcode, batches and expiry dates, balances as at a past date, stock per branch | – | open | – |
| IN-08 | Lines and stock card rows made in the same millisecond come back in any order (ids of `Guid.CreateVersion7` are random within it): a transfer can show "in" before "out" | open | – | done 2026-12-29 |
| IN-09 | Read in the code, not proven: a warehouse can be switched off while stock is being posted into it (no lock; items have one) | open | – | done 2026-12-29 |
| IN-10 | What IN-07 needs from the backend: search documents, barcode, balances as at a past date, stock per branch | open | – | open |

**Procurement (proc)** · Java: 31 of 31 routes

| ID | Gap | .NET | Frontend | Java |
|---|---|---|---|---|
| PR-00 | The module itself: what .NET has today | done | done | done 2026-12-29 |
| PR-01 | Requisitions | open | open | open |
| PR-02 | RFQs/tenders | open | open | open |
| PR-03 | Supplier evaluation | open | open | open |
| PR-04 | Price tolerance on invoice match + price variance account (v1: invoice price must equal order price) | open | open | open |
| PR-05 | Foreign-currency orders with stock lines (`ledger/026`, `proc/011`) | done 2026-12-30 | done 2026-12-30 | done 2026-12-30 |
| PR-17 | A bill or debit note for foreign goods that finance rejects leaves the order counted as invoiced, so goods received and not billed stays open (as PR-07) | open | – | open |
| PR-06 | Returns: the supplier's own credit note number, a printed return note | open | open | open |
| PR-07 | Returns: when finance rejects the debit note the return stays booked | open | – | open |
| PR-08 | Two order lines with the same item cannot be on one receipt or delivery (Inventory refuses the item twice) | open | – | open |
| PR-09 | Partial over-delivery tolerance | open | open | open |
| PR-10 | Budget commitments from open orders (ties to Budgets pending item) | open | open | open |
| PR-11 | GRNI rounding: receipt and bill round per line separately, may leave cents on split invoices | open | – | open |
| PR-12 | An e-mail to a supplier or customer has no address filled in for someone who may not see them | open | open | open |
| PR-13 | Orders: search beyond the newest 500 | open | open | open |
| PR-14 | Landed cost: a posted one cannot be corrected or taken back (now: a stock count or a journal) | open | open | open |
| PR-15 | Landed cost: the bill of the carrier or agent is entered by hand in payables against the landed cost account; nothing shows how much of that account is still waited for, per shipment | open | open | open |
| PR-16 | Import duty and VAT worked out from the customs value and tariff code | open | open | open |
| PR-18 | Type the total of a line instead of the price of one ("100 for 30,000"): the form works out the price of one, on orders, stock receipts and supplier invoices; the backends already keep 6 decimals | not needed | open | not needed |

**Sales (sales)** · Java: 42 of 42 routes

| ID | Gap | .NET | Frontend | Java |
|---|---|---|---|---|
| SA-00 | The module itself: what .NET has today | done | done | done 2026-12-29 |
| SA-01 | Prices: a discount on the whole order, prices for services (only stock items have one), approval of a price change (promotions with an end date: done with FD-06) | open | open | open |
| SA-02 | Quotes: copy or new version of one, customer accepts on-line, quote from a CRM opportunity, making the customer from a quote | open | open | open |
| SA-03 | Credit limit and overdue check when an order is approved; over it needs `sales.credit.override` and a reason, kept on the order | done 2026-12-30 | done 2026-12-30 | done 2026-12-30 |
| SA-04 | Invoice service lines without a delivery | open | open | open |
| SA-05 | Invoice before delivery (pro-forma / deposits) | open | open | open |
| SA-06 | Stock reserved for approved orders, first approved first served; free and reserved on the stock screens | done 2026-12-30 | done 2026-12-30 | done 2026-12-30 |
| SA-07 | Returns: one invoice per return | open | open | open |
| SA-08 | Returns: a waiting return is rejected, not corrected | open | open | open |
| SA-09 | Returns: a replacement is a new order | open | open | open |
| SA-10 | Returns: no printed return note | – | open | – |
| SA-11 | Returns: when finance rejects the credit note the return stays booked (enter a credit note by hand) | open | – | open |
| SA-12 | Decide: one person may not approve both the return and its credit or debit note, so a client with a single approver needs a second one (or approval switched off for one of the two) | open | open | open |
| SA-13 | An own income account per stock line (the form uses one for all; the API can), search beyond the newest 500 | open | open | open |
| SA-14 | Reserved stock is respected by deliveries only: a till sale, a manual issue or a transfer can still take it (the delivery then waits, with the reason) | open | – | open |
| SA-15 | Credit is checked when the order is approved, not again at delivery; a receipt not yet matched to an invoice is not counted as paid | open | – | open |
| SA-16 | A stock item's own tax was not filled in on quotes and sales orders (seen in the browser trial) | done 2026-12-31 | done 2026-12-31 | done 2026-12-31 |

**Point of sale (pos)** · Java: 16 of 16 routes

| ID | Gap | .NET | Frontend | Java |
|---|---|---|---|---|
| PS-00 | The module itself: what .NET has today | done | done | done 2026-12-29 |
| PS-01 | Use the price lists of Sales at the till, discounts and promotions (barcode lookup and a fixed price per item are done, FD-01) | open | open | open |
| PS-02 | Refunds/returns after cash-up (credit receipt, stock back in), exchanges | open | open | open |
| PS-03 | Customers on account (sale to an AR customer via `IReceivablesService`), loyalty points | open | open | open |
| PS-04 | Cash drops / pay-outs / float top-ups during a shift | open | open | open |
| PS-05 | Denomination count at cash-up | open | open | open |
| PS-06 | Variance approval above a limit | open | open | open |
| PS-07 | Offline mode proper: device registration, per-device receipt series, sync endpoint for a batch of sales | open | open | open |
| PS-08 | Receipt print/e-mail templates, fiscal device / e-TIMS (KRA) signing | open | open | open |
| PS-09 | Rounding rule per receipt, if a tax authority asks for it (today per line) | open | – | open |
| PS-10 | The shift list reads every sale of up to 500 shifts to add up totals: slow in a busy shop, needs a summary query | open | – | open |
| PS-11 | Item codes longer than 20 characters could not be sold at a till | done 2026-12-30 | – | done 2026-12-30 |
| PS-12 | Names of the ledger account and warehouse need `inv.stock.view` as well as `pos.setup.manage` | open | open | open |
| PS-13 | The ledger journal is shown as a number, without a link | – | open | – |

Shops and supermarkets (`docs/research/RETAIL_SUPERMARKET.md` has the reasons and the waves):

| ID | Gap | .NET | Frontend | Java |
|---|---|---|---|---|
| RT-01 | Till sales in the VAT return and the eTIMS queue | done 2026-12-30 | – | done 2026-12-30 |
| RT-02 | Fixed price and tax class per item at the till; change only with the right `pos.prices.change`, kept on the receipt line (done). Still open: a supervisor's PIN at the till instead of the cashier's own right | part: done 2026-12-30 | part: done 2026-12-30 | part: done 2026-12-30 |
| RT-03 | Oversold item: block only that line, let a supervisor correct the stock with a reason, post the rest (needs: Decision on TIS 6.29) | open | open | open |
| RT-04 | Hold and recall a sale (`pos.held_sales`, any till of the same warehouse, once); free a till and count it later (shift status `Counting`, booked on the day selling ended) | done 2026-12-31 | done 2026-12-31 | done 2026-12-31 |
| RT-25 | A list for the manager of held sales that were discarded, per cashier: taking the cash and discarding the basket is a known trick (the records are kept already) | open | open | open |
| RT-26 | Cost of the goods on each receipt line (now only per item and shift, when the shift is posted), so that profit per sale can be shown to those who may see it (RT-14 reports it) | open | open | open |
| RT-27 | Price history of an item on screen: old price, new price, who and when (it is in `inv.audit_log`, no screen shows it; goes with RT-09) | open | open | open |
| RT-05 | Till speed and safe scanning: exact match only for scans, sound and clear message, no full reload after each sale | – | done 2026-12-30 (sale screen still loads its lists again after each sale) | – |
| RT-06 | Scale labels: weight or price inside the barcode, rules per client (needs: FD-01) | open | open | open |
| RT-07 | Shop box: VSCU, direct printing, drawer, customer display, scale (needs: Hardware to test, KRA) | open | open | open |
| RT-08 | M-Pesa at the till: request to the phone, match incoming payments, refuse a used code, compare M-Pesa and card totals at close (needs: Safaricom account per client) | open | open | open |
| RT-09 | Price change list, shelf labels with price per unit, "label printed" check (needs: FD-06) | open | open | open |
| RT-10 | Vouchers and gift cards with a balance in the ledger (needs: KRA view on vouchers) | open | open | open |
| RT-11 | Waste reasons, counts by section, shrinkage report (needs: FD-01) | open | open | open |
| RT-12 | Supplier rebates and consignment stock (needs: Accountant) | open | open | open |
| RT-13 | Central buying and sharing goods over branches (needs: WD-02, WD-06, ID-07) | open | open | open |
| RT-14 | X, Z and item reports with KRA's fields; margin by item, group, hour, cashier (needs: RT-01) | open | open | open |
| RT-15 | GS1 2D codes: item, batch, expiry in one scan (needs: FD-02) | open | open | open |
| RT-16 | Card machine connected (needs: Bank or processor) | open | open | open |
| RT-17 | Stock movements and supplier invoices exchanged with eTIMS (needs: TX-01, KRA) | open | open | open |
| RT-18 | Hide float and cash taken from the cashier until the count is entered | done 2026-12-30 | done 2026-12-30 | done 2026-12-30 |
| RT-19 | A month with many receipts lists each one in the VAT return's documents; iTax wants sales to unregistered buyers as one sum | open | open | open |
| RT-20 | Clothes and baby shops: one article in sizes and colours, sold and counted per size | open | open | open |
| RT-21 | Wines and spirits: ask the age before a sale, sale hours of the licence, deposit on returnable bottles and crates, a bottle also sold by the tot | open | open | open |
| RT-22 | A sale sent later by a till that was offline gets the offers as they are when it arrives: one stopped or corrected in between is not found any more (needs: offline tills) | open | open | open |
| RT-23 | Offers for some shops or customers only, buy one item and get another, a limit per customer, what an offer has cost | open | open | open |
| RT-24 | Offers on quotes and orders in another currency: they are in the base currency only | open | open | open |
| BR-01 | The client's name and logo in the menu, on the sign-in page and the browser tab (`GET iam/brand`, needs no sign-in) | done 2026-12-30 | done 2026-12-30 | done 2026-12-30 |
| BR-02 | The client's colour, chosen under Settings, Organisation, Logo, colour, address and PIN; each user may still choose another and go back to it | done 2026-12-30 | done 2026-12-30 | done 2026-12-30 |
| BR-03 | Starter sets per kind of shop (baby shop, wines and spirits, hardware, chemist): modules, menu, item groups, roles, words. Part of FD-10 | open | open | open |

**HR, leave, attendance, payroll (hr)** · Java: 76 of 76 routes

| ID | Gap | .NET | Frontend | Java |
|---|---|---|---|---|
| HR-00 | The module itself: what .NET has today | done | done | done 2026-12-29 |
| HR-01 | Read in the code, not proven: `Employee.SetPayItems` replaces pay items without an `audit_log` row, so who changed them is not recorded | open | – | – |
| HR-02 | Country rule packs: pay items and rate versions per country; which country after Kenya is open (plan §14) | open | open | open |
| HR-03 | Arrears and back pay | open | open | open |
| HR-04 | Unpaid leave or absence entered after that month's payroll is not recovered later | open | open | open |
| HR-05 | Other day-rate bases (26 or 30 days) | open | open | open |
| HR-06 | Loans and advances with balances | open | open | open |
| HR-07 | Recurring deductions that stop at a balance | open | open | open |
| HR-08 | E-mail payslips and tax cards to staff | open | open | open |
| HR-09 | Bank payment file | open | open | open |
| HR-10 | Payroll taxes: an accountant checks one month | open | – | – |
| HR-11 | Payroll taxes: upload files in the exact formats of KRA (P10), NSSF and SHA | open | open | open |
| HR-12 | Payroll taxes: phone number on the SHA list | open | open | open |
| HR-13 | Payroll taxes: NSSF Tier I and II apart | open | open | open |
| HR-14 | Payroll taxes: NSSF limits before Feb 2026 | open | open | open |
| HR-15 | Payroll taxes: insurance relief | open | open | open |
| HR-16 | Payroll taxes: own pension, medical fund and mortgage interest before tax (30,000 / 15,000 / 30,000 a month; NSSF counts in the first) | open | open | open |
| HR-17 | Payroll taxes: tax-exempt staff | open | open | open |
| HR-18 | Payroll taxes: non-residents | open | open | open |
| HR-19 | Payroll taxes: benefits in kind | open | open | open |
| HR-20 | Payroll taxes: casuals | open | open | open |
| HR-21 | Payroll taxes: arrears | open | open | open |
| HR-22 | Payroll taxes: the employer's PIN on the P9 | open | open | open |
| HR-23 | Payroll taxes: a payslip with nothing deducted where everybody owes is only warned about after approval, not before | open | open | open |
| HR-24 | Pay net salaries through cash and bank (clear `Hr:NetPayAccountCode`) | open | open | open |
| HR-25 | Final dues: leave not taken and notice pay are not worked out (assign a fixed pay item before making the final pay) | open | open | open |
| HR-26 | Final dues: what is still owed after the final pay does not become a receivable | open | open | open |
| HR-27 | Final dues: no named person per department on the clearance | open | open | open |
| HR-28 | Final dues: company property is not read from fixed assets | open | open | open |
| HR-29 | Loans and other agreed deductions above two thirds are not cut or warned about | open | open | open |
| HR-30 | Off-cycle runs (bonus) | open | open | open |
| HR-31 | Multi-currency pay | open | open | open |
| HR-32 | Overtime from attendance | open | open | open |
| HR-33 | Maker-checker on salary and pay item changes (banks) | open | open | open |
| HR-34 | Permissions on payslip data (`hr.payroll.view`) | open | open | open |
| HR-35 | Personal data: bank details, encryption at rest of PIN and ID numbers, access logging | open | open | open |
| HR-36 | A wrong rate cannot be corrected (only a later one added) | open | open | open |
| HR-37 | The lists show at most 120 runs | open | open | open |
| HR-38 | Leave: approval by the line manager | open | open | open |
| HR-39 | Leave: who may take a kind (maternity) | open | open | open |
| HR-40 | Leave: different days per grade | open | open | open |
| HR-41 | Leave: leave year other than the calendar year | open | open | open |
| HR-42 | Leave: a holiday added later does not give days back | open | – | open |
| HR-43 | Leave: Sunday holidays move to Monday by hand | open | open | open |
| HR-44 | Leave: an employee is not told when HR enters leave for them | open | – | open |
| HR-45 | Attendance: shifts and rosters | open | open | open |
| HR-46 | Attendance: several time zones | open | open | open |
| HR-47 | Attendance: how long locations are kept (privacy) | open | open | open |
| HR-48 | Attendance: readers that only export files need a small connector | open | – | open |
| HR-49 | Attendance: live USSD provider not tried | open | – | – |
| HR-50 | Attendance: no rate limit on device calls | open | – | open |
| HR-51 | Attendance: the duty rosters of education and hospital do not read leave | open | – | open |
| HR-52 | Rest of HR scope: org structure, performance, training, discipline | open | open | open |
| HR-53 | Employment contracts: kind, first and last day, probation, renewals with their history, reminders. The signed paper and the template: HR-56 | done 2026-12-30 | done 2026-12-30 | done 2026-12-30 |
| HR-54 | Suspension on full, part or no pay: payroll, clock, attendance and sign-in go by it; the outcome leads to the leaving | done 2026-12-30 | done 2026-12-30 | done 2026-12-30 |
| HR-55 | Somebody comes back: new staff number that points to the earlier record | done 2026-12-30 | done 2026-12-30 | done 2026-12-30 |
| HR-56 | Contract papers: the company's templates with stamp or watermark, and signed copies per contract, kept in HR and seen only with HR rights (folder `Hr:StoragePath`) | done 2026-12-30 | done 2026-12-30 | done 2026-12-30 |
| HR-62 | Filling a contract template in with the person's details (name, dates, pay); today by hand | open | open | open |
| HR-63 | Contract papers are not scanned for viruses (as DK-11); staff cannot see their own signed contract | open | open | open |
| HR-57 | Pay kept back in a suspension is not paid back by itself when nothing is found (a fixed pay item for one month does it) | open | open | – |
| HR-58 | Import of contracts from Excel; many contracts at once | open | open | open |
| HR-59 | What a contract said before a change is only in the audit log, not on the screen; salary is not part of the contract | open | open | open |
| HR-60 | The user list does not show that an account is closed because the person left or is suspended | open | open | open |
| HR-61 | Somebody whose first day is still to come shows as "Working" in the list of employees | – | – | open |

**Tax (tax)** · Java: 20 of 20 routes

| ID | Gap | .NET | Frontend | Java |
|---|---|---|---|---|
| TX-00 | The module itself: what .NET has today | done | done | done 2026-12-29 |
| TX-01 | Live eTIMS: KRA OSCU/VSCU integration (device initialisation, item codes and classification, signing, QR on invoices), purchase invoice validation from eTIMS, credit notes | open | open | open |
| TX-02 | ITax upload files in the exact VAT3/WHT templates (today rpt CSV with the same columns), annual income tax and installment tax, amended returns, penalties and interest | open | open | open |
| TX-03 | Withholding deducted automatically on AP payments (rates per supplier/service) and posted to a WHT payable account | open | open | open |
| TX-04 | WHT received matched to AR receipts | open | open | open |
| TX-05 | Paying a return posts nothing to the ledger (enter a journal or bank payment too) | open | open | open |
| TX-06 | A filed return cannot be corrected, only a warning shows that its month changed | open | open | open |
| TX-07 | The eTIMS mode is in the settings file, no screen (our own PIN is on the settings screen since 2026-12-25) | open | open | open |
| TX-08 | No print | – | open | – |
| TX-09 | A prepared payroll return does not warn when payroll changed after it | open | open | open |
| TX-10 | Due dates moved for weekends/public holidays (today the plain day) | open | – | open |
| TX-11 | Input VAT time limit (claim within 6 months), excluding purchases without PIN, multi-company / branch PINs | open | open | open |
| TX-12 | Other countries (Uganda EFRIS, Tanzania VFD...) as swap-in gateways and obligation sets | open | open | open |
| TX-13 | The four tax reports (VAT sales, VAT purchases, withholding, filing calendar) come with `rpt` | done | done | done 2026-12-29 |
| TX-14 | Amounts owed from payroll: the place to plug in is there (`PayrollTaxSource`), `hr` fills it | done | done | done 2026-12-29 |
| TX-15 | On a 1280 px wide screen the Void button of the certificates list needs scrolling sideways | – | open | – |

**CRM (crm)** · Java: 35 of 35 routes

| ID | Gap | .NET | Frontend | Java |
|---|---|---|---|---|
| CR-00 | The module itself: what .NET has today | done | done | done 2026-12-29 |
| CR-01 | Leads, accounts and tickets are still visible to everyone in CRM | open | open | open |
| CR-02 | Change a ticket (subject, priority, contact) | open | open | open |
| CR-03 | Take a contact who left off the list | open | open | open |
| CR-04 | Move a contact to another account | open | open | open |
| CR-05 | Make a customer in receivables from an account (today `customerCode` is typed in, not checked) | open | open | open |
| CR-06 | Sales quotation or order from a won opportunity | open | open | open |
| CR-07 | Unique index on the account name that ignores upper/lower case (the service checks it; two at the same moment could pass) | open | – | open |
| CR-08 | Campaigns (plan.md §6), lead scoring and auto-assignment rules, web-to-lead form, duplicate lead detection | open | open | open |
| CR-09 | E-mail/calendar sync, ticket escalation (a late ticket is told once to whoever has it), business-hours SLA clock | open | open | open |
| CR-10 | Customer portal for tickets | open | open | open |
| CR-11 | Ticket attachments via `Edms.Contracts.IDocumentAttachments` | open | open | open |
| CR-12 | Merge duplicate accounts | open | open | open |
| CR-13 | Pipeline in a base currency (FX), forecast by expected close month, win/loss reports | open | open | open |

**Documents (edms)** · Java: 13 of 13 routes

| ID | Gap | .NET | Frontend | Java |
|---|---|---|---|---|
| DM-00 | The module itself: what .NET has today | done | done | done 2026-12-29 |
| DM-02 | Log downloads (who read what) | open | open | open |
| DM-03 | OCR and full-text search (pgvector / AI extraction later per plan §11) | open | open | open |
| DM-04 | E-signature hooks | open | open | open |
| DM-05 | Check-out / locking | open | open | open |
| DM-06 | Approval workflow for documents | open | open | open |
| DM-07 | Retention rules by category (auto keep-until) and disposal workflow after retention | open | open | open |
| DM-08 | Other stores (S3 / Azure Blob), encryption at rest, virus scan on upload, clean-up of unreferenced files | open | – | open |
| DM-09 | Integrity check job (re-hash stored files against versions) | open | – | open |
| DM-10 | Rename or move a folder (documents can be renamed and moved) | open | open | open |
| DM-11 | Attach a document that is already there to a record | open | open | open |
| DM-12 | Choosing a folder does not show what is in the folders below it | open | open | open |
| DM-13 | Only the newest 200 found | open | open | open |
| DM-14 | Attachments on other modules' screens: purchase orders, supplier bills, employees, assets, CRM (`<Attachments record=…>` plus a line in `screens/edms/shared.tsx` `recordPages`); done for legal contracts, cases, obligations | – | open | – |

**Legal (legal)** · Java: 22 of 22 routes

| ID | Gap | .NET | Frontend | Java |
|---|---|---|---|---|
| LG-00 | The module itself: what .NET has today | done | done | done 2026-12-29 |
| LG-01 | The reminders' details come in English from the API | open | – | open |
| LG-02 | A step of a case cannot be corrected | open | open | open |
| LG-03 | Contract templates / clause library, amendments (value or terms change), obligations per contract (SLAs, deliverables) | open | open | open |
| LG-04 | Matter budgets vs fees | open | open | open |
| LG-05 | Fees in foreign currency | open | open | open |
| LG-06 | Fees for matters without a case/contract | open | open | open |
| LG-07 | Case parties/witnesses list, court calendar sync, provisions for litigation (IAS 37 journal) from exposure | open | open | open |

**Projects (prj)** · Java: 27 of 27 routes

| ID | Gap | .NET | Frontend | Java |
|---|---|---|---|---|
| PJ-00 | The module itself: what .NET has today | done | done | done 2026-12-29 |
| PJ-01 | A project invoice that is rejected in receivables still counts as billed, and its hours cannot be billed again | done 2026-12-29 | done 2026-12-29 | done 2026-12-29 |
| PJ-02 | Take someone off the team (now: only their role and rates change) | open | open | open |
| PJ-03 | Delete a task (now: close it) | open | open | open |
| PJ-04 | Undo a reached milestone | open | open | open |
| PJ-05 | Hours the manager adds for someone else do not show under the manager's own "Time": that person sends them | open | open | open |
| PJ-06 | Weekly timesheet grid, timer | open | open | open |
| PJ-07 | Project reports screen (`prj.reports.view` has no screen) | open | open | open |
| PJ-08 | Feed costs automatically: procurement bills, inventory issues and payroll calling `IProjectCosting` (contract built, callers not wired) | open | – | open |
| PJ-09 | Feed costs automatically: a project dimension on GL journals in `fin` for project P&L in the ledger | open | open | open |
| PJ-10 | WIP accounting entries (accrue unbilled revenue / capitalise costs) and revenue recognition by % complete | open | open | open |
| PJ-11 | Sub-tasks (WBS hierarchy), task dependencies and Gantt dates, resource planning and capacity | open | open | open |
| PJ-12 | Timesheet weeks (submit a week at once), leave/holidays from `hr`, approval through the shared approval settings, reminders (needs notifications) | open | open | open |
| PJ-13 | Budgets by cost type and revisions with approval | open | open | open |
| PJ-14 | Purchase commitments (open POs) against budget | open | open | open |
| PJ-15 | Retentions on milestone invoices, progress billing by % complete, credit notes for a project invoice, multi-currency projects | open | open | open |
| PJ-16 | Team members linked to `iam` users / `hr` staff (today free-text user names) | open | open | open |

**Healthcare (hms)** · Java: 45 of 45 routes

| ID | Gap | .NET | Frontend | Java |
|---|---|---|---|---|
| HM-00 | The module itself: what .NET has today | done | done | done 2026-12-29 |
| HM-01 | A visit is closed when it is billed, before its invoices are approved in receivables: if they are rejected the visit cannot be billed again | done 2026-12-29 | done 2026-12-29 | done 2026-12-29 |
| HM-02 | An appointment's day is the UTC day: one before 03:00 in Kenya shows on the day before | done 2026-12-29 | – | done 2026-12-29 |
| HM-03 | `PUT visits/{no}/pre-auth` takes the number as `?number=` and silently ignores a JSON body | open | – | open |
| HM-04 | Changing the payer of an open visit | open | open | open |
| HM-05 | Moving an appointment (cancel it and book again) | – | open | – |
| HM-06 | What was finished today in the laboratory and pharmacy | open | open | open |
| HM-07 | Changing a service's department or item and a ward's gender | open | open | open |
| HM-08 | People are shown by user name in notes, vital signs and results | open | open | open |
| HM-09 | The PDF of a claim list has no totals per payer | – | open | – |
| HM-10 | Services are charged when they are ordered, medicines when dispensed: an order that is never done stays on the bill unless it is cancelled (the screens say so before discharge and billing) | open | open | open |
| HM-11 | Nursing: medication administration record (MAR), nursing notes and care plans, fluid charts | open | open | open |
| HM-12 | Nursing: doctor's ward rounds | open | open | open |
| HM-13 | Theatre (bookings, procedures, anaesthesia notes), maternity (antenatal, delivery, newborn), dental, optical, physiotherapy | open | open | open |
| HM-14 | Deposits and advance payments at admission, interim bills, a cashier desk with receipts (today receipts in AR), credit limits per payer, waivers/discounts with approval | open | open | open |
| HM-15 | Claims: SHA/insurer APIs (e-claims, eligibility checks, pre-auth requests), claim rejections and resubmission, remittance matching to AR receipts | open | open | open |
| HM-16 | Claims: smart-card/biometric member verification | open | open | open |
| HM-17 | Lab: reference ranges per test, panels with parameters, specimen tracking and barcodes, analyser interfaces (HL7/ASTM) | open | open | open |
| HM-18 | Lab: radiology reports with images (PACS/DICOM) | open | open | open |
| HM-19 | Pharmacy: prescriptions with dose/frequency/duration, drug interactions and allergies, returns to stock, controlled-drug register, expiry by batch (first to expire is dispensed since FD-02; the batch is not shown at the pharmacy) | open | open | open |
| HM-20 | MOH reports (MOH 705/717, KHIS/DHIS2), notifiable diseases | open | open | open |
| HM-21 | ICD-10 code list (today free codes with a format check) | open | open | open |
| HM-22 | Patient portal, telemedicine, SMS/email reminders (needs notifications) | open | open | open |
| HM-23 | HL7 FHIR API | open | – | open |
| HM-24 | Merging duplicate patients | open | open | open |
| HM-25 | Visit numbers per branch, doctor-specific consultation fees, packages (e.g. maternity package price), staff linked to `hr`/`iam` users (today free-text clinician) | open | open | open |
| HM-26 | Correcting a wrong diagnosis (today it stays; add another primary), cancelling a billed visit (credit in AR) | open | open | open |

**Education (edu)** · Java: 83 of 83 routes

| ID | Gap | .NET | Frontend | Java |
|---|---|---|---|---|
| ED-00 | The module itself: what .NET has today | done | done | done 2026-12-29 |
| ED-01 | Fees: credit notes from edu when an item/bursary changes after billing (needs an AR credit contract), bursaries over several terms or a year, automatic sibling discount by guardian, balances and payments in the fee statement (needs an AR balance contract), family statements, clearance before promotion, bus routes as their own list with pickup points | open | open | open |
| ED-02 | Boarding: a boarder becoming a day scholar after billing is not credited (do it in AR; top-ups only add) | open | open | open |
| ED-03 | Report cards one at a time (no whole class), marks pasted from a spreadsheet, exeats that are over (only who is out now), renaming a dormitory, removing a teacher from a subject (only another one) or a grading scale, a teacher's own week needs `edu.students.view`, a lesson outside the plan by another teacher | open | open | open |
| ED-04 | Moving everyone up can be done at any time of the year (the dialog says who graduates) | open | open | open |
| ED-05 | Duty roster: read teachers' leave from `hr` (today away dates are passed in), weekend/boarding duty slots, duty types (gate, dining, games) with their own counts | open | open | open |
| ED-06 | Boarding: dormitory masters/matrons, room inspections, sick bay | open | open | open |
| ED-07 | Timetable: rooms/labs (room clashes), double periods, period times and breaks, a teacher's preferred/free periods as soft rules, editing requirements and unavailability after creation (today: new timetable), departments as their own list (today free text on subjects), cover from `hr` leave automatically | open | open | open |
| ED-08 | Link teachers (`StaffNo`) to `hr` employees through an `Hr.Contracts` lookup (today free text) | open | open | open |
| ED-09 | Issue to students charged to their AR account | open | open | open |
| ED-10 | Applicant pipeline before admission (apply, interview, offer), documents in EDMS, CBC/8-4-4 competency (rubric) grading besides percentage scales | open | open | open |
| ED-11 | Per-subject out-of per exam, subject positions on the merit list, KCSE-style mean grade from points, selected best-N subjects | open | open | open |
| ED-12 | Teaching assignments per term (today per year: a mid-year change credits the whole year to the new teacher) | open | open | open |
| ED-13 | Attendance per lesson (today one daily register), absence alerts to guardians | open | open | open |
| ED-14 | Parent portal APIs | open | open | open |
| ED-15 | Result slips as PDF in bulk | – | open | – |
| ED-16 | SMS results to guardians (needs notifications) | open | open | open |
| ED-17 | Reports filter by campus scope (today slips/merit list/students list do; reports show every stream) | open | – | open |
| ED-18 | The list of fees per grade shows a grade's lines in no fixed order (the single view sorts them) | done 2026-12-29 | – | done 2026-12-29 |

**Bank back-office (bnk)** · Java: 24 of 24 routes

| ID | Gap | .NET | Frontend | Java |
|---|---|---|---|---|
| BK-00 | The module itself: what .NET has today | done | done | done 2026-12-29 |
| BK-01 | The journal and the day are saved separately: if saving the day fails after the journal is posted, removing and importing that day again would meet the old journal | open | – | done 2026-12-29 |
| BK-02 | A posted day shows today's account mapping, not the one it was posted with | open | open | open |
| BK-03 | One person with both the import and the post permission can import and post a day alone (no second person) | open | – | open |
| BK-04 | A rejected request comes back at every comparison with HR | open | open | open |
| BK-05 | Comparing and sending are started by hand (no schedule) | open | open | open |
| BK-06 | Reasons for people left out and errors of core banking come in English from the API | open | – | open |
| BK-07 | Real gateway adapters per core banking product (T24, Flexcube, Finacle, BR.NET, Craft Silicon cores): API or file drop (CSV/SFTP) for user admin | open | – | open |
| BK-08 | Read back the core's user list to reconcile (today our register is trusted) | open | open | open |
| BK-09 | Automatic GL fetch from core banking (scheduled job, file formats per product) instead of the import API | open | open | open |
| BK-10 | Reconciliation report of core totals vs ledger balances per account | open | open | open |
| BK-11 | Scheduled sync and process jobs (today API calls), same-day leaver alerts (needs notifications), dormant-user and password-age reports from the core | open | open | open |
| BK-12 | Periodic access recertification (managers confirm their staff's roles), segregation-of-duties rules (role pairs no one may hold), temporary/acting roles with an end date | open | open | open |
| BK-13 | HR employee branch field (today branch comes from the department org unit or the default) | open | open | open |
| BK-14 | Leavers and suspended staff lose access: their user cannot sign in or go on with a session (setting `Hr:CloseSignInAfterLeaving`) | done 2026-12-30 | done 2026-12-30 | done 2026-12-30 |
| BK-15 | Bank-specific setup template (chart of accounts, posting rules, roles, wording) and regulator reports (CBK) fed from the ERP side | open | open | open |

**Staff tickets (desk)** · Java: 21 of 21 routes

| ID | Gap | .NET | Frontend | Java |
|---|---|---|---|---|
| DK-00 | The module itself: what .NET has today | done | done | done 2026-12-29 |
| DK-01 | Stages: a forced order (only the next stage allowed), who may move to which stage, other stages per category, time spent per stage in the ranking, a notice for moves between stages, choosing the tester in the same step (today: Pass on) | open | open | open |
| DK-02 | Following a ticket (tagging people) without being assigned | open | open | open |
| DK-03 | "Waiting for someone else": a stage can be named so, but the clock runs on while the assignee waits | open | open | open |
| DK-04 | Comments cannot be edited or deleted | open | open | open |
| DK-05 | No search in descriptions and comments | open | open | open |
| DK-06 | The list stops at the newest 1000 tickets (page it on the server like journals) | open | open | open |
| DK-07 | Assigning to a team or department | open | open | open |
| DK-08 | A ticket made from another module's record | open | open | open |
| DK-09 | Working hours per branch | open | open | open |
| DK-10 | Countries with summer time (`Desk:UtcOffset` is fixed) | open | – | open |
| DK-11 | Files are not in Documents (`edms`) and are not scanned for viruses | open | open | open |
| DK-12 | Those of deleted tickets are kept | open | – | open |

**Reporting (rpt)** · Java: 11 of 11 routes

| ID | Gap | .NET | Frontend | Java |
|---|---|---|---|---|
| RP-00 | The module itself: what .NET has today | done | done | done 2026-12-29 |
| RP-01 | Reports from the other modules (aged AR/AP, stock valuation, payroll register, depreciation schedule, POS Z report, CRM pipeline) | open | – | open |
| RP-02 | Codes such as project, exam or payer are typed, not picked | open | open | open |
| RP-03 | A schedule cannot be deleted, only switched off | open | open | open |
| RP-04 | "today" in the backend is the UTC day (before 03:00 in Kenya that is yesterday) | open | – | open |
| RP-05 | Row-level scope (branch/department) in data providers | open | – | open |
| RP-06 | Excel (ClosedXML) and PDF (Gotenberg/QuestPDF) engines | open | – | open |
| RP-07 | Per-client templates (`reports/templates/`) | open | open | open |
| RP-08 | Golden-file tests per engine | open | – | open |
| RP-09 | `reporting` schema views on a read replica | open | – | open |
| RP-10 | Deliver scheduled output by e-mail and into EDMS (today: stored run + download) | open | open | open |
| RP-11 | Retention/clean-up of old files | open | – | open |
| RP-12 | Background jobs with progress for big reports (today every run is synchronous) | open | open | open |
| RP-13 | BI dashboards (Superset) with signed embed tokens | open | open | open |

**Users, sign-in, settings (core)** · Java: 51 of 51 routes, `system/modules` 1 of 1

| ID | Gap | .NET | Frontend | Java |
|---|---|---|---|---|
| ID-00 | Company details, changing settings, menu and licence per client (`system/modules`): what .NET has today | done | done | done 2026-12-29 |
| ID-01 | Change a user's name or e-mail address, or a role's name: there is no way after they are created | open | open | open |
| ID-02 | Forgot password by e-mail, IP/terminal restrictions, access-token deny-list on lock (today a locked user keeps a valid access token up to 15 min) | open | open | open |
| ID-03 | 2FA: TOTP (authenticator app) with recovery codes, `Iam:MfaRequired` per role | open | open | open |
| ID-04 | SMS/e-mail OTP as an option | open | open | open |
| ID-05 | Biometric / passkeys (WebAuthn: fingerprint or face on the device), as a second factor or password-less sign-in | open | open | open |
| ID-06 | Supervision (work always waits for a checker) is per module; per record type (e.g. only journals) if a client asks | open | open | open |
| ID-07 | Branch on records and lists filtered by it: only School, Hospital and Projects do; journals, invoices, stock, staff, tills and the rest do not (`IOrganisation`, `ICurrentUser.CanSeeOrgUnit`; text `scope.hint` per module) | open | open | open |
| ID-08 | External (OIDC) mode: org scope claims are not added yet (scoped users would see every unit), add them in the claims transformation | open | – | open |
| ID-09 | Staff first: HR creates the employee, approval creates the user (role from job or department, branch from the employee) and sends a one-time link to set the password; the same link for a forgotten password. Needs `IUserProvisioning`, `POST iam/auth/activate`. Users made by an administrator stay possible | open | open | open |
| ID-10 | SCIM provisioning, cache External-mode permissions | open | – | open |
| ID-11 | Signed licence file for `EnabledModules` (today plain config) | open | – | open |
| ID-12 | Check on PostgreSQL: approval of a role change deletes old rows before flipping is_proposed (unique index) | open | – | – |
| ID-13 | Login: the backend sees the frontend server's address, not the user's (security events, rate limits): pass it on and trust it only from the frontend | open | open | open |
| ID-14 | Settings: lists (exempt tax codes, allowed file types), licensed modules and menu order stay in the file | open | open | open |
| ID-15 | Settings: no setting per branch | open | open | open |
| ID-16 | Settings: changing the goods-received or fees-owed account does not move what is on the old one | open | – | open |
| ID-17 | Security events: more than the newest 1,000 of a period, export to a file. Organisation: a unit cannot move to another parent | open | open | open |
| ID-18 | Approving a user, a role or a setting does not refuse when it was changed after the approver opened it (documents do, `changedAt`) | open | open | open |
| ID-19 | A licensed module without one it needs stops the start with a clear message | done | – | done 2026-12-29 |
| ID-20 | Changing the company's details needs no second person | open | open | open |

**Notifications and waiting list (core)** · Java: with core

| ID | Gap | .NET | Frontend | Java |
|---|---|---|---|---|
| NO-00 | Notifications and the waiting list: what .NET has today (on Java without news of tickets: they come with `desk`; dates to watch come with each module) | done | done | done 2026-12-29 |
| NO-01 | SMS (needs a provider), push to a phone | open | open | open |
| NO-02 | Approvals outside `ApprovableEntity`: project time and banking access requests | open | open | open |
| NO-03 | Branches: someone limited to one branch hears of every record they have the permission for | open | – | open |
| NO-04 | Users of an outside sign-in provider (only users in `iam.users` with roles are told) | open | – | open |
| NO-05 | Finished or failed scheduled reports | open | – | open |
| NO-06 | Mail text in other languages | open | – | open |
| NO-07 | The closed days of a client (reminders use the plain day) | open | – | open |
| NO-08 | Approve or reject several from the list | open | open | open |
| NO-09 | What was sent back to me | open | open | open |
| NO-10 | Someone who stands in for an absent approver | open | open | open |
| NO-11 | At most 200 per kind are read | open | – | open |
| NO-12 | An approver whose own leave was entered by HR sees it although they may not decide on it | open | – | open |
| NO-13 | Someone limited to one branch sees every branch (as with notifications) | open | – | open |

**Printing, mail, downloads** · Java: with core

| ID | Gap | .NET | Frontend | Java |
|---|---|---|---|---|
| PM-00 | Letterhead and sending papers by e-mail: what .NET has today (on Java the letterhead, the queue and writing messages to a folder; see the row on the mail server) | done | done | part |
| PM-01 | Real mail server not tried: Gmail refused the app password of 2026-12-28; a new one goes into `appsettings.Development.local.json` (`Mail:Password`), restart, "Send again". When the server closes the connection during sign-in the reason shown is only "connection was closed" | open | – | – |
| PM-02 | Port 465 (needs another mail library, so a package) | open | – | open |
| PM-03 | Several documents in one mail | open | open | open |
| PM-04 | Payslips (employees have no address), quotations, supplier payment advice | open | open | open |
| PM-05 | The message in the client's own words (a template) | open | open | open |
| PM-06 | HTML mail | open | – | open |
| PM-07 | Bounces that arrive later | open | – | open |
| PM-08 | Old messages are never cleaned up (each holds its PDF) | open | – | open |
| PM-09 | The sender's own copy | open | open | open |
| PM-10 | ETIMS number and QR code on the invoice | open | open | open |
| PM-11 | Own details per branch | open | open | open |
| PM-12 | The client's colours | open | open | open |
| PM-13 | Excel and CSV files have no letterhead | – | open | – |
| PM-14 | A list's file does not name the filters chosen beside the search box | – | open | – |
| PM-15 | Lists loaded in parts hold only the rows loaded so far (the file says so) | – | open | – |
| PM-16 | No PDF above 3,000 rows | – | open | – |
| PM-17 | No statement above 1,000 documents or receipts | – | open | – |
| PM-18 | All payslips of a run in one PDF | – | open | – |
| PM-19 | Scheduled PDFs (need an engine in the backend) | open | – | open |
| PM-20 | No paper for sales invoice matches, supplier invoice matches, tax returns, assets and projects beyond their lists | – | open | – |
| PM-21 | Sending through a mail server: Java has no mail library here (`spring-boot-starter-mail` must be downloaded, ask first); until then only `zen36.mail.pickup-folder` works and `iam/mail/setup` says not ready without it | done | done | open |
| PM-22 | The audit log holds a second copy of every PDF that is e-mailed (`iam.audit_log`, whole file); Java writes only its size | open | – | done 2026-12-29 |

**Correcting waiting records** · Java: done with each module

| ID | Gap | .NET | Frontend | Java |
|---|---|---|---|---|
| CO-00 | Correcting orders, stock documents, quotes and returns: what .NET has today (invoices, receipts, bills, payments, bank entries, notes and refunds are on Java) | done | done | done 2026-12-29 |
| CO-01 | Goods receipts, deliveries, asset runs, changes and disposals, and payroll runs can still only be rejected | open | open | open |
| CO-02 | No "send back" for documents | open | open | open |
| CO-03 | Two people correcting at once: the last save wins (only decisions check the version) | open | open | open |
| CO-04 | No screen shows the older versions (they are in the audit log) | open | open | open |

**Outside apps**

| ID | Gap | .NET | Frontend | Java |
|---|---|---|---|---|
| OA-01 | Connected apps: an app gets its own identity and key, only the permissions ticked for it, can be switched off, last use shown, calls limited per minute, its changes logged under its name | done 2026-12-29 | done 2026-12-29 | done 2026-12-29 |
| OA-02 | Acting for an employee when the client's app has its own sign-in: the app sends the staff number, allowed only for "mine" permissions, logged as "app X for E001"; or both use one outside sign-in (`Auth` External mode) | open | open | open |
| OA-03 | Telling other systems: signed webhooks per app (leave approved, clocked in, employee added or left, payslip ready), written in the same transaction (outbox), sent again after a failure, list of what was sent | open | open | open |
| OA-04 | Calls from a browser on another address (allowed origins per client) | open | – | open |
| OA-05 | Staff app on a phone: a session of 30 idle minutes is too short, push messages | open | open | open |
| OA-06 | A smaller published contract for outsiders with a promise that it does not break, and a test key | open | open | open |
| OA-07 | The count of calls per minute is per server: with two servers an app gets twice its limit | open | – | open |
| OA-08 | Behind a web server on another machine every call seems to come from that server: allowed addresses then need the forwarded address | open | – | open |
| OA-09 | A list of each app's calls (only the last use and refusals are kept) | open | open | open |

**Our clients** (`clients`, our own office only; .NET on purpose, one installation needs one server)

| ID | Gap | .NET | Frontend | Java |
|---|---|---|---|---|
| CL-00 | Register of clients: form in eight steps, every version kept, settings file for .NET or Java, list of what is done by hand | done 2026-12-29 | done 2026-12-29 | – |
| CL-01 | A change here does not reach the client's server by itself: the file is put there by hand | open | open | – |
| CL-02 | A second person approves a change of a client | open | open | – |
| CL-03 | Colours and logo of the client in the form | open | open | – |
| CL-04 | Signed licence with an end date (plan.md section 6) | open | open | open |
| CL-05 | Ticking off the work done by hand, with who and when | open | open | – |

**Moving data from an old system** (`docs/research/DATA_MIGRATION.md`)

| ID | Gap | .NET | Frontend | Java |
|---|---|---|---|---|
| MG-01 | Import of accounts, customers, suppliers, items, staff, students from Excel or CSV: check first, then all or nothing (`POST .../import`, `RowImport`, at most 2,000 rows; `src/screens/import`) | done 2026-12-29 | done 2026-12-30 | done 2026-12-29 |
| MG-02 | The number in the old system kept on each record, so that an import can be repeated | open | open | open |
| MG-03 | Opening balances: trial balance, open invoices and bills, stock, bank, assets, against one account that ends at zero | open | open | open |
| MG-04 | Staff: leave days, pay and tax of the year so far | open | open | open |
| MG-05 | Comparison of old and new, to print and sign | open | open | open |
| MG-06 | Separate area for copied tables, with matching lists | open | open | open |
| MG-07 | Readers for SQL Server, MySQL and Oracle | open | – | open |
| MG-08 | Archive of old history, search and print only | open | open | open |
| MG-09 | Imports by webhook: another system sends its records in with its app key, through the same import step (asked by the user 2026-12-29, after MG-01; `iam/015`-`016`, `contracts/imports.json`, `src/screens/settings/apps/hook*.tsx`) | done 2026-12-30 | done 2026-12-30 | done 2026-12-30 |
| MG-10 | Webhooks that change records already there, not only add new ones | open | open | open |
| MG-11 | Webhooks from senders that cannot set a header: signed messages (HMAC), form-encoded bodies | open | open | open |
| MG-12 | A person is told when a delivery is refused | open | open | open |
| MG-13 | Old delivery rows are cleaned up after a time | open | – | open |
| MG-14 | Lists of matching values for webhooks (their "M" is our "Male") | open | open | open |
| MG-10 | Java lists that are not paged show at most 1,000 records: after a big import the rest cannot be found in the list | - | open | open |

**Days, time and calendars**

| ID | Gap | .NET | Frontend | Java |
|---|---|---|---|---|
| TZ-01 | The company's time zone is a setting (with approval), applied at once | done 2026-12-29 | done 2026-12-29 | done 2026-12-29 |
| TZ-02 | Times of scheduled reports are still in UTC | open | open | open |
| TZ-03 | The browser shows times in the zone of the user's computer, not of the company | – | open | – |
| CA-01 | Month and week calendar in leave, appointments, activities, tax and legal | – | done 2026-12-29 | – |
| CA-02 | Calendar in project milestones, school terms and exams, duty rosters, ticket deadlines | – | open | – |
| CA-03 | One calendar of the whole company | open | open | open |
| ML-01 | The Java server writes mail to a folder only, it does not send it | done | – | open |

**Screens and use**

| ID | Gap | .NET | Frontend | Java |
|---|---|---|---|---|
| UX-01 | Typed work does not survive a reload (drafts) | – | open | – |
| UX-02 | Search box for the menu when there are many screens | – | open | – |
| UX-03 | `Menu:Screens` hides screens but is not a lock (permissions are) | open | open | open |
| UX-04 | Login: forgot/reset password, first administrator page, OIDC button, a page with your own sessions (sign out elsewhere) | open | open | open |
| UX-05 | Skin, light/dark, open menu parts and favourites are kept per device, not on the user's account; needs a user-settings endpoint | open | open | open |
| UX-06 | Login: several frontend servers need sticky sessions (`renew.ts` remembers renewals in memory) | – | open | – |
| UX-07 | Login: uploads through the BFF stop at Next's 10 MB proxy limit | – | open | – |
| UX-08 | The browser tab says "Employee" instead of the person's name after a reload (seen on record pages; the tab in the app is right) | – | open | – |
| UX-09 | `npm audit` not looked at | – | open | – |
| UX-10 | Many packages in `package.json` are not used yet (charts, PDF, Excel...) | – | open | – |
| UX-11 | Login: "Use another account" sent the user back to the same dialog | – | done 2026-12-29 | – |

**Industries** (`docs/INDUSTRY_PLAN.md`: ten shared foundations FD, then the sectors, with the order of work)

| ID | Gap | .NET | Frontend | Java |
|---|---|---|---|---|
| FD-01 | Item groups, packs, barcodes, price and tax per item. Sell a crate or a bottle, stock counts bottles; several barcodes per item and per pack. Buying in packs is IN-03 | done 2026-12-30 | done 2026-12-30 | done 2026-12-30 |
| FD-02 | Batches, expiry and serial numbers. First expired goes out first; recall: where did this batch go? Serial numbers are IN-13 | part: batches done 2026-12-30 | part: batches done 2026-12-30 | part: batches done 2026-12-30 |
| FD-03 | Landed cost and foreign orders into stock. Freight, duty and clearing shared over the goods by value, weight or quantity. Foreign orders are PR-05 | done 2026-12-30 | done 2026-12-30 | done 2026-12-30 |
| FD-04 | Analysis codes on ledger lines. Department, project, fund or branch on every line, filled by the modules, in every report and budget | open | open | open |
| FD-05 | Credit control and reserved stock. Limit and overdue check on orders, with an approved exception | done 2026-12-30 | done 2026-12-30 | done 2026-12-30 |
| FD-06 | Price rules. Promotions with dates, buy-X-get-Y, prices with tax included, one engine for Sales and the till. Left over: RT-22, RT-23, RT-24 | done 2026-12-31 | done 2026-12-31 | done 2026-12-31 |
| FD-07 | Withholding and retention. Tax kept from supplier payments; part of a bill held back and released later | open | open | open |
| FD-08 | Recipes and production (new shared module `mfg`): bill of materials, production order, output, wastage, cost | open | open | open |
| FD-09 | Costs flow into projects. Purchases, stock issues and pay reach the project by themselves | open | open | open |
| FD-10 | Start by sector. Choosing a sector at onboarding switches on its modules, loads its accounts, roles and words | open | open | open |
| WD-01 | Import file: order, shipment, documents, clearing costs, arrival, landed cost per item. Left over: WD-07 | done 2026-12-31 | done 2026-12-31 | done 2026-12-31 |
| WD-02 | Goods on the way: stock in transit between branches, received with differences. Left over: IN-16 | done 2026-12-31 | done 2026-12-31 | done 2026-12-31 |
| WD-03 | Van sales: load a van, sell and collect on the route, return and settle at night. Works on a phone, without a signal | open | open | open |
| WD-04 | Routes and customer visits, order taking by the sales person | open | open | open |
| WD-05 | Margin per customer, item and sales person; commission | open | open | open |
| WD-06 | Reorder proposal from sales speed and delivery time, turned into orders | open | open | open |
| WD-07 | Shipments: scans of the papers on the file, dates per container, tracking by the carrier (duty from the tariff is PR-16) | open | open | open |
| MF-01 | Bill of materials with versions, several levels, planned loss, by-products | open | open | open |
| MF-02 | Production order: planned, released, materials issued, output received by batch, closed with differences | open | open | open |
| MF-03 | Cost: material, labour and overhead into work in progress, then into finished goods | open | open | open |
| MF-04 | Material planning: from orders and forecast to what to buy and make, and when | open | open | open |
| MF-05 | Work centres and capacity, simple schedule board | open | open | open |
| MF-06 | Quality checks on receipt and output, stock on hold | open | open | open |
| MF-07 | Trace a batch both ways: supplier to customer (bought and sold goods: done; through production: needs MF-01) | part 2026-12-30 | part 2026-12-30 | part 2026-12-30 |
| CN-01 | Bill of quantities per project, with budget and actual per line | open | open | open |
| CN-02 | Progress certificates to the client: valuation, retention, advance recovered, tax | open | open | open |
| CN-03 | Subcontractors: contract, certificate, retention, withholding | open | open | open |
| CN-04 | Site stores: stock issued to a project line, returned, counted | open | open | open |
| CN-05 | Plant and equipment: hours, fuel, hire charged to projects | open | open | open |
| CN-06 | Variations with approval | open | open | open |
| CN-07 | Property: units for sale with instalments; units for rent with leases, rent runs and arrears. Its own module (`prop`) once a client asks | open | open | open |
| PH-01 | Dispense at the till: prescription kept, label printed, pharmacist named | open | open | open |
| PH-02 | Expiry board: what expires in 30, 60, 90 days (done); return to supplier from the board, a notice before it expires | part 2026-12-30 | part 2026-12-30 | part 2026-12-30 |
| PH-03 | Controlled drugs register | open | open | open |
| PH-04 | Insurance sale at the till: member, co-payment, claim list | open | open | open |
| PH-05 | Same medicine, other brand | open | open | open |
| NG-01 | Donors, grants and their terms, budget per grant line in the donor's currency | open | open | open |
| NG-02 | Restricted and free funds: every cost names its fund, no fund spends another's money (uses FD-04) | open | open | open |
| NG-03 | Stop or warn when a cost is not allowed, out of period or over budget | open | open | open |
| NG-04 | Donor report: budget against actual in the donor's own lines and currency | open | open | open |
| NG-05 | Sharing common costs over grants by a rule, with the proof kept | open | open | open |
| NG-06 | Pay split over grants from timesheets | open | open | open |
| NG-07 | Partners who receive part of a grant: advances, returns, open balances | open | open | open |
| HO-01 | Rooms, rates by season, reservations on a calendar, check-in and check-out | open | open | open |
| HO-02 | Guest bill: room, meals and bar on one account, split, deposit, company pays | open | open | open |
| HO-03 | Tables, open orders, kitchen and bar tickets, moving and splitting a table | open | open | open |
| HO-04 | Recipe takes stock when a dish is sold; planned against counted use (uses FD-08) | open | open | open |
| HO-05 | Housekeeping: room state, tasks, faults | open | open | open |
| HO-06 | Night close: charges the rooms, closes the day | open | open | open |
| HO-07 | Events and conference packages | open | open | open |
| HO-08 | Booking sites (channel manager) | open | open | open |
| SV-01 | Contracts with a billing plan: monthly retainer, fixed price, hours, renewals | open | open | open |
| SV-02 | Weekly timesheet grid (PJ-06, PJ-12) | open | open | open |
| SV-03 | Planned against real hours per person, profit per client | open | open | open |
| AG-01 | Flock, herd or field with a season: start, inputs, losses, output, close (module `agri`) | open | open | open |
| AG-02 | Cost per bird, egg, litre or bag; compared with earlier seasons | open | open | open |
| AG-03 | Feed mixing (uses FD-08), vaccination and spraying plan with waiting days | open | open | open |
| AG-04 | Harvest into batches, traced to the customer (uses FD-02) | open | open | open |
| AG-05 | Buying from many small farmers: weighing, grade, advance, payment | open | open | open |

**Safe and sound practice** (looked through on 2026-12-30: headers, sign-in, crashes, watching the servers)

| ID | Gap | .NET | Frontend | Java |
|---|---|---|---|---|
| BP-01 | No rules sent to the browser on what a page may run, or that no other site may show it in a frame | – | done 2026-12-30 | – |
| BP-02 | One screen that breaks took every open tab with it | – | done 2026-12-30 | – |
| BP-03 | `/health` of the contract was missing on Java | done | – | done 2026-12-30 |
| BP-04 | `/health` says the server is up, not that its database answers: a second address for that | open | – | open |
| BP-05 | Many users tried with one password from one address: only each user is locked after three tries, the address is not slowed down. Somebody can also lock others out on purpose | open | – | open |
| BP-06 | Failures in the browser are not collected anywhere: we hear of them only when somebody calls | – | open | – |
| BP-07 | Tests with fixed dates start to fail when the day has passed (one did on 2026-12-30, corrected): look for more | open | – | open |

**Testing and operations**

| ID | Gap | .NET | Frontend | Java |
|---|---|---|---|---|
| OP-00 | The Java server on a real port with the same screens (tests run in memory) | – | open | open |
| OP-01 | Shared contract test suite: run the same HTTP checks against .NET (5080) and Java (5081) | open | – | open |
| OP-02 | Integration tests not yet covering: branch maps with `Iam:Branches` on, timetables and duty rosters, appointments → visit, credit notes, year-end close, external OIDC mode | open | – | – |
| OP-03 | Component tests (only the skin contrast test so far) and Playwright flows | – | open | – |
| OP-04 | Outbox/event bus to replace the idempotent cross-module posting stand-in | open | – | open |
| OP-05 | Demo data not seeded yet: fee structures, exams, purchase/sales orders | open | – | – |
| OP-06 | Production: generate the RSA key (`Auth:SigningKeyPath`) and set `Iam:BootstrapToken` via env/secrets, never git | open | – | open |
| OP-07 | Demo business data from Java: until then `Zen36.Host seed-demo` (the ledger's reports came with `rpt` on 2026-12-29) | done | – | open |
| OP-09 | Posting took a second database connection from a pool of 10: about ten people posting at the same moment waited for each other until they timed out (found and proven 2026-12-29 with 20 at once; .NET has a pool of 100 and was not tried) | open | – | done 2026-12-29 |
| OP-08 | A malformed request (missing or unknown field) gets the same status but names the field differently: .NET `errors.CertificateNo` without a code, Java `errors.body`/`errors.name` with `request.invalid` | open | – | open |

**Databases made before a feature** (`seed-demo` adds missing users, not permissions; the office `zen36_dev` has all of these)

| Before | Missing |
|---|---|
| 2026-12-24 | demo pay items and payroll, taxes, projects; accounts 1590, 3200, 6500, 6590; `rpt.schedules.manage` and `fa.` for the accountant; `pos.shifts.view_all` for Approver and Read only (Approver also `pos.sales.void`) |
| 2026-12-25 | `core.settings.approve` for the approver |
| 2026-12-28 | `core.mail.send` for accountant, sales manager, salesperson |
| 2026-12-29 | `desk.*` for the demo roles; `NITA` among the usual taxes |

**Closed**

| ID | Gap | .NET | Frontend | Java |
|---|---|---|---|---|
| CO-90 | Correcting invoices, receipts, bills, payments and bank entries that wait; an approval of an older version is refused | done 2026-12-28 | done 2026-12-28 | done 2026-12-29 |
| AR-90 | Credit notes, use of credit, refunds (both sides) | done 2026-12-28 | done 2026-12-28 | done 2026-12-29 |
| GL-90 | List of journals, who posted, which module, which reversal | done 2026-12-23 | done 2026-12-23 | done 2026-12-29 |
| BU-90 | Budget against actual showed 0 spent for a closed year (the closing journal was counted) | done | – | done 2026-12-29 |
| CB-90 | Reconciliation of an earlier day counts items matched later as open | done 2026-12-23 | done 2026-12-23 | done 2026-12-29 |

## Built, with notes worth knowing

**Ledger: AR**
- Credit notes, cancelling an invoice, use of credit (+ FX), refunds, statement with them (2026-12-28)

**Ledger: AP**
- Debit notes, cancelling a bill, use of supplier credit, refunds (2026-12-28)

**Ledger: Cash and bank**
- CSV or pasted statement import, read in the browser, with repeats left out (2026-12-23)

**Procurement (proc)**
- Returns to supplier (stock out + debit note) (2026-12-29)
- Foreign orders into stock (2026-12-30): a receipt takes the ledger's rate of its day (`exchange_rate`), stock comes in at price x rate. The order line keeps what is not billed yet in base currency (`unbilled_value`); a bill line carries it as `base_net` and clears exactly that, the rest goes to `Ledger:RealizedFxAccountCode`. Debit notes the same
- Landed cost (2026-12-30): `LC-`, policy `proc.landed_cost`, rights of goods receipts. Shares freight and duty over 1 to 20 posted receipts into one warehouse; Inventory posts it as `CostChange` (`SV-`, `IStockCosting`): value without quantity, may be dated before the last movement. The part for goods already gone goes to `Procurement:SoldGoodsCostAccountCode`, or the item's adjustment account
- The purchase forms fill their lists from `GET proc/choices` (names only), so a buyer needs no ledger or inventory permission (2026-12-29)
- Demo user `buyer` (BUYER, Purchasing officer): Procurement without approvals (2026-12-29); also in the Java backend's demo levels

**Sales (sales)**
- Quotes and quote → order; price lists, prices per customer, line discounts (2026-12-29)
- Returns from customer (stock back in + AR credit note) (2026-12-29)

**HR and payroll (hr)**
- Pro-rata pay for joiners and leavers, unpaid leave and absence lower the pay; each switched per client (2026-12-29)
- Kenyan PAYE, NSSF, SHIF, housing levy, NITA; monthly returns with schedules; yearly tax card P9 (2026-12-29)
- Leaving: notice, pay held from a chosen month, clearance list per client, final pay less what was not returned (2026-12-29)
- What was not returned is taken only until all deductions reach two thirds of the pay, setting (2026-12-29)
- Leave (kinds and days per client, quarter/half days, public holidays, approval, balances, carry over) and attendance (ways of clocking in chosen per client: scan, at the place, remote, app, PIN, fingerprint/face, card, USSD) (2026-12-29)

**Outside apps (a client's own staff app or site, any module)**
Works today: everything goes through the API in `contracts/openapi.yaml`; an app where staff sign in with their ZEN36 user calls `/auth/login` and the "mine" endpoints (`hr/leave/mine`, clocking) with that user's permissions; clock devices and USSD have their own keys. To build (plan "How helpers plug in"):

**EDMS (edms)**
- Screens (2026-12-24): folders, search, upload, versions, view (PDF, pictures, text only: never a type the file claims itself), keep-until, legal hold, archive; `Attachments` for any record; upload attaches at once; a relative `Edms:StoragePath` is under the app's folder (Development: `App_Data/documents`, not in git)

**Legal (legal)**
- Screens (2026-12-24): contracts, cases, obligations, reminders, lawyers' fees, files on each. API: `PUT` for waiting contracts, open cases and obligations (migration `legal/004`), `GET legal/choices`, `createdBy`; reminders and fees show only the kinds the user may see; a contract that renews by itself stays in the reminders until its renewal is recorded

**CRM (crm)**
- Opportunities (2026-12-24): without `crm.opportunities.view_all` a user sees only those they own or entered and those without an owner; also in the pipeline and activities
- Changing details of accounts, contacts, open leads, open opportunities and activities; `GET crm/choices`; names in the lists (2026-12-24)

**POS (pos)**
- Permissions (2026-12-24): without `pos.shifts.view_all` a user sees, sells on and closes only shifts in their own name (`pos.shift_not_yours`)

**Identity and access (core / iam)**
- `[RequirePermission]` on every endpoint (2026-12-22): ledger, HR, inventory, FA, procurement, sales, POS, CRM, EDMS, legal added; new fin.ar/ap/bank/budgets/setup/periods and pos.view permissions; architecture test `Every_endpoint_needs_a_permission` keeps it so (sign-in-only list: own session/password, own timetable, reporting checks per report, stock create checks per kind)

**Documents and downloads (whole system)**
- 2026-12-24, like S24: `<PreviewButton of={() => doc}>` (`src/components/documents`) shows a PDF and a spreadsheet, then downloads PDF, Excel or CSV. A `Doc` (`src/lib/documents`) says what is in it; pdfmake and exceljs make the files in the browser, fetched only when a preview opens. New document: write a `papers.ts` builder in the module's screens folder; `markOf` prints NOT APPROVED, REJECTED or CANCELLED across it
- On every `DataTable` list to search (the rows found), `StatementTable` with `period`, reports and report runs (made from the stored CSV), invoices, bills, receipts, payment vouchers, customer and supplier statements, journals, bank entries, sales and purchase orders, delivery notes, goods received notes, stock documents, payslips, payroll, till slips, shift reports
- 2026-12-24 Letterhead: logo, name, address, contacts and KRA PIN (`iam.company_details`, `GET/PUT iam/company`; Settings, Organisation, the company's menu). Asked at every preview. `PictureField` shrinks a chosen picture in the browser
- 2026-12-28 E-mail: `<EmailButton of to mark>` beside the preview on customer invoices, receipts, statements, sales orders, delivery notes and purchase orders; not on a paper that is pending, rejected or cancelled (checked by the screen, the server cannot tell). Queue `iam.mail_messages` (`iam/mail`, `core.mail.send`, `core.mail.view` = everyone's), sent by `MailWorker` with 5 tries, kept with its PDF; Settings, Sent emails. Set up in the settings file, section `Mail` (STARTING.md); in Development it only writes files. Customers and suppliers have an `email`; "How to pay" on unpaid invoices and customer statements

**Reporting (rpt)**
- Screens (2026-12-24): catalogue of every module's reports, run on the screen, preview and download, earlier runs, schedules in the user's own time with days that move along. A schedule stops when its owner may not sign in any more and sees only the owner's branches; month tokens (`@prevMonth`, `@prevMonthYear`) for the tax reports; schedules can be changed by their owner

**Healthcare (hms)**
- Screens (2026-12-24, `src/screens/hospital`): patients (own page with covers, visits, files), appointments by day, queue and vital signs, visit (notes, diagnoses, orders, charges; summary on paper), laboratory and imaging (a second person confirms), pharmacy with stock, wards and beds, billing and claims, set-up. API: `hms/choices`, corrections of payers, services (income account too), wards and patients, automatic patient numbers (P0001), visit history, in bed now, billed visits; a visit shows only what the user's permissions allow (notes only to `hms.clinical`), and a read-only user can no longer move a visit

**Projects (prj)**
- Screens (2026-12-24): projects with tasks, team, milestones, time, costs and invoices; own time; approvals; billing with a preview; forms get customers, accounts, tax codes and people from `prj/choices`, so nobody needs ledger or user permissions

**Banking (bnk)**
- Screens (2026-12-24): access per person, comparison with HR, access requests (approve, reject, send, send again), daily GL totals (import from a file or cells, choose missing accounts, post, remove), mapping of jobs, branches and accounts. API: choices, remove a map or a day not posted, retry a failed request, journal id on a day (migrations `bnk/003`, `bnk/004`)

**Tax (tax)**
- Screens (2026-12-24): filing calendar, returns (prepare, file, pay, the invoices behind a VAT return), certificates that can be voided, eTIMS queue, taxes we file with a first month. A draft whose books changed cannot be filed before it is prepared again
- PAYE/NSSF/SHIF/AHL/NITA start from what payroll owes (2026-12-29)

**Education (edu)**
- Screens (2026-12-24): set-up, students (admit, move, leave, move everyone up, fees, extras, files), class register and summary, exams with mark sheets, combined results, merit list, report card, fees (per grade range, copy, bill, bursaries), duty rosters, boarding with exeats, timetable (made, moved, published, cover). API: `GET edu/choices`, changing terms/grades/classes/subjects/exams, lists of rosters, timetables, fee structures and billed students, one exam with its mark sheets, removing what was never used (migration `edu/010`)
- Kenyan tax and filing: moved to the `tax` module (built 2026-12-22; its gaps under "Tax (tax)"); school fee invoices are posted AR invoices, so they reach VAT schedules and the eTIMS queue

**Java backend (backends/java)**
- Maven wrapper, migration runner (same contract and checksums as .NET; fresh Java-built DB identical to .NET-built), dev sign-in + `@RequirePermission`, problem+json, audit stamps + `audit_log`, UUID v7 ids (2026-12-22)
- Ledger: accounts, fiscal periods, journals post/get/reverse; `LedgerApiTests` (MockMvc, throw-away DB)
- Sign-in port (2026-12-22): login, RS256 tokens (same claims, issuer, audience, key id; `zen36.auth.signing-key-path` = .NET `Auth:SigningKeyPath` makes tokens work on both), JWKS, refresh rotation + reuse detection, idle/session limits, logout, lockout, password rules/history/expiry/change, `/iam/me`, security events; .NET password hashes verify in Java; `IdentityApiTests`
- Identity admin (2026-12-23): bootstrap, users, roles, maker-checker, lock/unlock, disable, reset, sessions, permission and security-event lists, org units and branch scope (`org_unit` claim), `Organisation` contract, demo users (`seed-demo`, users and roles only); `IdentityAdminApiTests`
- Permission architecture test (2026-12-23): `ArchitectureTests` (every endpoint has `@RequirePermission` with a permission some `modules/*.json` declares)
- Rest of ledger (2026-12-23): currencies, rates, tax codes, posting rules + post by rule, AR, AP, cash and bank with reconciliation, budgets, statements, year-end, contracts for other modules (`ledger.contracts`); all 136 identity + ledger routes compared with .NET: same path, permission and success code
- Audit JSON (2026-12-23): written by a Hibernate listener (`AuditLog`), full values on create, changed ones on update, like EF
- .NET maker-checker self-approval fixed (2026-12-23): editing only the child rows of someone else's Pending record (role permissions, user roles, posting rule lines, budget lines) now makes the editor the maker (`ApprovableEntity.TakeEdited` + save interceptor), so they cannot approve it; `MakerCheckerApiTests`

**Frontend**
- Installed with npm (2026-12-23; `package-lock.json`, pnpm dropped); `contracts/openapi.yaml` was not valid YAML (31 unquoted texts), fixed, types generate
- Own component set (`src/components/ui`), 15 colour skins + any picked colour, light/dark/device mode, phone and tablet layouts, `/settings/appearance`, `/design` gallery; home, accounts and journal pages moved onto it
- Screens as tabs (2026-12-23, idea from S24, its gaps N17 and N20 avoided): `src/components/workspace`, `src/lib/screens.ts`; kept alive while hidden, unsaved dot, ask before closing or reloading, limit 12/6, scroll per tab
- Tabs, menu folding and favourites are per user (2026-12-23)
- Collapsible module menu (2026-12-23): groups, folding sections, several open and remembered, favourites, icon strip, Ctrl+B, Ctrl+K search, phone drawer; 90 planned screens listed for development only
- Per-client set-up (2026-12-23, `modules/README.md`): modules, order, entries per module (`Licensing` + `Menu`), served by `/system/modules`. **Fixed on the way:** a client's shorter `EnabledModules` was merged with the default list, so it got modules it had not bought; a module without one it needs crashed with an unreadable error
- Login (2026-12-23): httpOnly session cookie, renewal in `src/proxy.ts`, sign-in page (S24 layout, demo users), forced and own password change, sign out, sign-in box over the page when the session ends, menu per role (`needs` in `screens.ts`)
- General ledger screens (2026-12-23): journals (list, filters, one journal, reverse), fiscal periods (add, close, reopen); new `GET /ledger/journals`
- Receivables screens (2026-12-23): customers (add, edit, activate), invoices and receipts (enter, approve, reject), aged receivables. Invoices, bills, receipts and payments in the API now say who entered them (`createdBy`, `createdAt`); the Java port has none of these endpoints yet
- Payables screens (2026-12-23): suppliers, bills (with the supplier's own invoice number), payments, aged payables. Same screens as receivables (`src/screens/ledger/trade/`), told apart by a `Side`
- Cash and bank screens (2026-12-23): bank accounts, bank entries (money in, money out, transfer), reconciliation (import, match by hand or automatically, enter a line in the books, undo, remove). Backend fix: a reconciliation of an earlier day now counts items matched after it as open
- Reports, budgets, year-end and set-up screens (2026-12-23): trial balance, profit and loss, balance sheet, budgets (even or by month, against actual), year-end close, tax codes, currencies and rates, posting rules. **Finance is complete (23 of 92 menu screens).** Screens now lie in one folder per module (`src/screens/ledger/...`). Backend: `changedBy` on budgets, rules, tax codes and rates; budget actuals no longer fall to 0 after the year is closed
- Users and roles screens (2026-12-23): users (add, change roles, approve, reject, lock with a reason, unlock, disable, reset password, sign out everywhere, sign-ins and security), roles (permissions per module, what a change adds and removes). The API now says who made the waiting change (`changedBy`, not in the Java answers yet)
- Organisation and security events screens, branches per user (2026-12-23): company, branches and departments as a tree (add, rename, switch off and on), everyone's security events by period and kind, "What a user may see" on the user's page. API: `branches` in `/iam/me` (Iam:Branches; the screens hide branches when off), `from`/`to` on security events, event `Enabled`; .NET and Java
- Procurement screens (2026-12-23): purchase orders (new, approve, close, cancel; views still to receive, late, received but not invoiced), goods receipts (part receipts, post again when stock refused), supplier invoices matched at the order price into an AP bill. API: `createdBy`/`createdAt` on orders and receipts; an order closed early can still be invoiced for what came in (Sales the same)
- Correcting documents that wait for approval (2026-12-28): customer invoices, receipts, supplier bills, payments, bank entries, purchase orders, sales orders, stock documents. `PUT` on each (same permission and checks as a new one), number kept, waits again, whoever corrected it cannot approve it; an approval of an older version is refused (`changedAt`, `audit.changed_since_seen`); the audit log keeps the old lines; documents made by another module (`source_module`) are not corrected here. Frontend: `components/documents/correct.tsx` (`CorrectButton`, `useDocumentForm`), addresses `.../:id/correct`
- Inventory screens (2026-12-23): items (own page with stock per warehouse and stock card), warehouses, stock documents (receive, issue, move, count; approve, post again), balances, reorder list. API: `createdBy`/`createdAt` on stock documents, `documentId` on moves, `GET inv/accounts` (account names for people without the ledger; `Ledger.Contracts.IAccountList`)
- Sales screens (2026-12-24): sales orders (new, approve, close, cancel; views still to deliver, late, delivered but not invoiced), deliveries (part deliveries, what is in stock beside each line, post again), invoices from deliveries into Receivables. API: sales orders are numbered `SO-` (were `PO-`), `createdBy`/`createdAt` on orders and deliveries. Order form and close/cancel shared with Procurement (`components/orders`)
- Point of sale screens (2026-12-24): Sell (open a shift, tap/search/scan items, last price and tax filled in, stock left, split payment, change, receipt), shifts (cash-up without showing what is expected, short/over, post again, void a sale), tills, payment methods
- Fixed assets screens (2026-12-24): register with totals, new asset (also taken on from an old register), depreciation to come, moves, additions/revaluations/write-downs, disposals with gain or loss, depreciation runs month by month with a preview, categories; journals and post again
- HR and payroll screens (2026-12-24): employees (own pay items, payslips), pay items with dated rates and tax bands, payroll run with a preview, approval, post again, payslip to print; correcting a pay item's name/accounts and a hire date
- CRM screens (2026-12-24): accounts, leads, opportunities, pipeline, activities, tickets
- Legal and Documents screens (2026-12-24)
- School and Hospital screens (2026-12-24)
- Settings screen (2026-12-25), so every planned screen is built. A module declares what a client may change (`IModule.Settings`, words in `en.json` as `settings.item.<key>`; unit tests check both); everything else stays in the settings file on purpose (secrets, paths, gateway and eTIMS modes, rounding, code prefixes and fee currencies that existing records rely on). Changes are rows in `iam.setting_changes`, maker-checker (`core.setting`, permission `core.settings.approve`), laid over the file by `SettingsLoader` at once and every minute (other copies of the API). New options class: `ConfigureLive` when a class takes `IOptions<T>`; new approvable record: add `Setting.Approval(X.RecordType)` to its module
- Maker-checker gap closed (2026-12-23, .NET and Java): `maker` column on all 22 approvable tables, set when a record is added or edited (`MarkEdited`), not by other changes. Approval is refused to the maker and to whoever last changed the record; `changedBy` in the API is the maker, also once decided. New approvable table: add `maker`
- Set-up records and budgets now keep who entered them once decided (`maker`, above). Empty on records decided before 2026-12-23: the audit log has it
- One "waiting for my approval" list across modules (2026-12-29)

**Planned modules (user questions 2026-12-21)**
- `tax`: built 2026-12-22 (v1; gaps under "Tax (tax)")
- `prj`: built 2026-12-22 (v1; gaps under "Projects (prj)")
- Banking pack: built 2026-12-22 (v1; gaps under "Banking (bnk)")

**Staff tickets (`desk`, asked by the user 2026-12-24, built 2026-12-28).** Tasks between colleagues; tickets of customers stay in the CRM.
Decided by the user: a late ticket goes to a person named per category; time limits count working hours only. Chosen by us: a
deleted ticket disappears but its history stays in the database (only open tickets can be deleted); files up to 50 MB (setting);
a solved ticket closes by itself after 7 days (setting); whoever made, has, had or stands behind a ticket sees it, all with
`desk.tickets.manage_all`.
- Ticket with number, severity, status, owner, assignee; settings per severity; working hours and closed days; late marking and escalation; passing on; activity; comments and files (pictures and videos shown in place); edit and delete by the owner; notifications; ranking per person and the report `desk.performance`
- Stages per client (asked by the user 2026-12-28; `desk/003`): own names, order, more or fewer of them, on Ticket set-up. Each has a fixed meaning (new, assigned, in progress, reopened, solved, testing, closed); deadlines, news and ranking go by the meaning, never by the name. Testing stops the time but does not close by itself; a failed test goes back to who solved it and counts as reopened
- The same roles in an existing database do not get `desk.*` by themselves: given to the demo roles in `zen36_dev` (2026-12-29); any other old database: on the Roles screen

**Cross-cutting**
- Demo users for Development: `Zen36.Host seed-demo` (9 levels, password 123456; STARTING.md "Test data")
- Demo business data in `seed-demo` (`DemoDataSeeder`, through the API; STARTING.md table)
- Integration tests, migrations and triggers on PostgreSQL: every module, 51 tests (2026-12-22, `docs/TEST_LOG.md`)

## History
- 2026-12-15: plan.md, references cloned + de-gitted, .gitignore, Claude setup (CLAUDE.md, .claude/).
