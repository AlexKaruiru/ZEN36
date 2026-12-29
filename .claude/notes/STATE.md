# Where we stopped

Updated by `/zen-handoff`. Read this first on a new PC or in a new session.

## Now
- **Date:** 2026-12-15, office PC (can build .NET; no npm, Docker, PostgreSQL or Java).
- **Done:** `STARTING.md` written. First skeleton of everything:
  - contract v0.1;
  - .NET Host, SharedKernel with base classes and automatic audit, Infrastructure.Common, Ledger module,
    InitialLedger migration with DB guards, unit/architecture/integration tests;
  - Java shell; Next.js frontend with BFF; db/postgres scripts; docker-compose; `tools/zen.ps1`.
  - The old "Utils/Common" folder was reviewed, folded into SharedKernel/Auditing (lessons in its README) and deleted.
  - Claude: new skills `/zen-add-entity` and `/zen-add-endpoint`, new `contract-checker` agent, test-runner uses `zen.ps1`.
- **Uncommitted:** everything since 2702102 (references/, .gitignore, CLAUDE.md, .claude/, STARTING.md, docs/, contracts/,
  backends/, frontend/, db/, infra/, modules/, tools/). User commits and pushes.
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

## Progress score (70 / 100 on 2026-12-29)

Changed 2026-12-29: Sales 65 to 74 (quotes, price lists, customer prices, line discounts built and tried), Screens 84 to 85 (waiting for approval); the total stays 70.
Changed 2026-12-29, 69 to 70: HR 70 to 77 (Kenyan deductions, returns and P9 built and tried), Tax 60 to 64 (payroll taxes start from payroll).

Scored with the rules of S24 (`S24/PROGRESS.md` 5.2): plain average, no weights; built but only unit-tested stays under 80; nothing passes 85 before a
full month is walked end to end; a missing basic counts however much else is built; what waits for an outside party (KRA, insurers, core banking, mail or SMS
provider, accountant, server) is not done; a change of score names its reason and date. .NET and frontend together; Java (2 of 18 modules) is not in it.
Judged from the open list below, the test suites and the browser trials, not from a fresh review of the code.

| Area | Score | What holds it down |
|---|---|---|
| Ledger, periods, budgets, year-end | 78% | no comparison with last year or budget, no cash-flow statement, no cost centres |
| Receivables and payables | 78% | no withholding tax on payments, no payment runs |
| Cash and bank | 75% | foreign-currency bank accounts; one statement line to several entries |
| Fixed assets | 75% | part-month depreciation, partial disposal, maintenance |
| Inventory | 68% | basics missing: batches and expiry, units, item groups |
| Procurement | 72% | no requisitions or quotations from suppliers; no price tolerance |
| Sales | 74% | no credit-limit check, no reserved stock, no deposits or pro-forma |
| Point of sale | 62% | no price list or barcode, no refund after cash-up, no offline tills |
| HR, leave, attendance, payroll | 77% | no bank file, loans or KRA upload files; an accountant has not checked a month |
| Tax | 64% | live eTIMS and iTax files (outside: KRA) |
| CRM | 68% | correcting details, customer or order from a won deal |
| Documents (EDMS) | 70% | no permission per folder; most modules cannot attach yet |
| Legal | 75% | templates, amendments |
| Projects | 72% | costs from other modules not fed in; rejected invoice counts as billed |
| Healthcare | 60% | insurer/SHA claims (outside), drug charts, theatre, deposits |
| Education | 70% | bulk report cards, parents' access, fee balances |
| Bank back-office | 62% | no adapter for a real core banking system (outside) |
| Staff tickets | 80% | search in text, teams |
| Reporting | 65% | most modules have no reports in the catalogue; no delivery by mail |
| Users, sign-in, settings | 75% | basics missing: forgot password, two-step sign-in, changing a user's e-mail |
| Printing, mail, notifications | 72% | never sent through a real mail server; no SMS |
| Screens and use | 85% | no drafts after a reload; no month walked end to end |
| Testing and quality | 72% | no scripted browser tests, no CI, no month walked end to end, no load test |
| Operations | 35% | no server, deployment guide, backup and restore, or alerts; one compose file, /health and logs |

## Pending (not done)
Features left out of each module's v1, kept here until built. Tick and move to "Now" when done.

**Ledger: AR**
- [x] Credit notes, cancelling an invoice, use of credit (+ FX), refunds, statement with them (2026-12-28)
- [ ] Both sides: undo a use of credit; a refund out of several credits at once; credit notes to eTIMS (KRA wants them); a part used in foreign currency may leave a cent on the control account
- [ ] Both sides: aging and the credit limit look at unpaid invoices only, credit that is left is not taken off (it is on the customer's page)
- [ ] Notes and refunds are not wired into school fees, hospital, projects and POS (their invoices can be credited in receivables, the module does not hear of it)
- [ ] Java port does not know `credit_used` / `amount_credited`: a receipt's `unallocated` there is too high once credit is used
- [ ] Unrealised FX revaluation; aging as of a past date

**Ledger: AP**
- [ ] AR receipts and AP payments: `bankAccountCode` is a GL account code (named like a Cash & bank account); accept a bank account code (resolve to its GL account) and rename, found in API testing 2026-12-22
- [x] Debit notes, cancelling a bill, use of supplier credit, refunds (2026-12-28)
- [ ] A supplier's credit note number used twice is not refused
- [ ] Withholding tax (VAT / income tax, Kenya)
- [ ] Payment runs/batches
- [ ] Supplier bank details (sensitive: encrypt + approval)
- [ ] Extract a shared invoice/settlement base if a third AR/AP-like document appears

**Ledger: Cash and bank**
- [x] CSV or pasted statement import, read in the browser, with repeats left out (2026-12-23)
- [ ] Foreign-currency bank accounts; MT940/CAMT/Excel statement files; the backend itself does not refuse a repeated import
- [ ] Java port: reconciliation has the old month-end cut-off (items matched after the date are missing) and no `createdBy` / `matched`
- [ ] One statement line to several journal lines and the other way round; reconciliation sign-off per period; cheque register

**Ledger: Budgets**
- [ ] Budget per cost centre/department (needs dimensions on journal lines)
- [ ] Commitments (open POs) in available; hard control over budget; copy from last year; versions/locking

**Ledger: Reports + year-end**
- [ ] Comparatives (last year, budget); account groups/subtotals; cash-flow statement
- [ ] Export (rpt module); finance-admin permission on year-end close

**Fixed assets (fa)**
- [ ] Part-month (pro-rata) depreciation
- [ ] Separate tax depreciation book
- [ ] Partial disposal
- [ ] Maintenance
- [ ] Create an asset from a supplier bill or a stock issue (Purchasing v1 now exists: add a PO line kind "asset")
- [ ] Sale via AR invoice; revaluation down against an existing reserve; impairment reversal
- [ ] Asset tags/barcodes; attachments (edms)

**Inventory (inv)**
- [ ] FIFO valuation (weighted average only now)
- [ ] Item groups with default accounts; units conversion; serial/batch numbers
- [ ] Reservations; landed cost; issues from sales (sales)
- [ ] Posting uses one module-wide lock: revisit (per-item locks) if volume grows

**Procurement (proc)**
- [ ] Requisitions; RFQs/tenders; supplier evaluation
- [ ] Price tolerance on invoice match + price variance account (v1: invoice price must equal order price)
- [ ] Foreign-currency orders with stock lines (needs FX into inventory cost)
- [x] Returns to supplier (stock out + debit note) (2026-12-29)
- [ ] Returns: the supplier's own credit note number, a printed return note; when finance rejects the debit note the return stays booked
- [ ] Two order lines with the same item cannot be on one receipt or delivery (Inventory refuses the item twice)
- [ ] Landed cost; partial over-delivery tolerance
- [ ] Budget commitments from open orders (ties to Budgets pending item)
- [ ] GRNI rounding: receipt and bill round per line separately, may leave cents in GRNI on split invoices
- [x] The purchase forms fill their lists from `GET proc/choices` (names only), so a buyer needs no ledger or inventory permission (2026-12-29)
- [x] Demo user `buyer` (BUYER, Purchasing officer): Procurement without approvals (2026-12-29); not in the Java backend's demo levels
- [ ] An e-mail to a supplier or customer has no address filled in for someone who may not see them
- [ ] Licence check: `proc` needs `inv` enabled (manifest says so; host does not enforce dependencies yet)

**Sales (sales)**
- [x] Quotes and quote → order; price lists, prices per customer, line discounts (2026-12-29)
- [ ] Prices: a discount on the whole order, prices for services (only stock items have one), promotions with an end date, prices with tax included, approval of a price change
- [ ] Quotes: copy or new version of one, customer accepts on-line, quote from a CRM opportunity, making the customer from a quote
- [ ] Credit-limit / overdue check when the order is approved (AR has ExposureAsync; not called from sales yet)
- [x] Returns from customer (stock back in + AR credit note) (2026-12-29)
- [ ] Returns: one invoice per return; a waiting return is rejected, not corrected; a replacement is a new order; no printed return note; when finance rejects the credit note the return stays booked (enter a credit note by hand)
- [ ] Decide: one person may not approve both the return and its credit or debit note, so a client with a single approver needs a second one (or approval switched off for one of the two)
- [ ] Invoice service lines without a delivery; invoice before delivery (pro-forma / deposits)
- [ ] Reserve stock on approved orders (v1: stock is only checked on delivery)
- [ ] Licence check: `sales` needs `inv` enabled (same gap as proc)

**HR and payroll (hr)**
- [ ] Country rule packs (seed pay items + rate versions per country); which country first is an open decision (plan §14)
- [x] Pro-rata pay for joiners and leavers, unpaid leave and absence lower the pay; each switched per client (2026-12-29)
- [ ] Arrears and back pay; unpaid leave or absence entered after that month's payroll is not recovered later; other day-rate bases (26 or 30 days)
- [ ] Loans and advances with balances; recurring deductions that stop at a balance
- [ ] E-mail payslips and tax cards to staff; bank payment file
- [x] Kenyan PAYE, NSSF, SHIF, housing levy, NITA; monthly returns with schedules; yearly tax card P9 (2026-12-29)
- [ ] Payroll taxes: an accountant checks one month; upload files in the exact formats of KRA (P10), NSSF and SHA; phone number on the SHA list; NSSF Tier I and II apart; NSSF limits before Feb 2026
- [ ] Payroll taxes: insurance relief; own pension, medical fund and mortgage interest before tax (30,000 / 15,000 / 30,000 a month; NSSF counts in the first); tax-exempt staff; non-residents; benefits in kind; casuals; arrears; the employer's PIN on the P9
- [ ] Payroll taxes: a payslip with nothing deducted where everybody owes is only warned about after approval, not before
- [ ] Pay net salaries through cash and bank (clear `Hr:NetPayAccountCode`)
- [x] Leaving: notice, pay held from a chosen month, clearance list per client, final pay less what was not returned (2026-12-29)
- [ ] Final dues: leave not taken and notice pay are not worked out (assign a fixed pay item before making the final pay); what is still owed after the final pay does not become a receivable; no named person per department on the clearance; company property is not read from fixed assets
- [x] What was not returned is taken only until all deductions reach two thirds of the pay, setting (2026-12-29)
- [ ] Loans and other agreed deductions above two thirds are not cut or warned about
- [ ] Off-cycle runs (bonus); multi-currency pay; overtime from attendance
- [ ] Maker-checker on salary and pay item changes (banks); permissions on payslip data (`hr.payroll.view`)
- [ ] Personal data: bank details, encryption at rest of PIN and ID numbers, access logging; anyone with `hr.employees.view` sees them
- [x] Leave (kinds and days per client, quarter/half days, public holidays, approval, balances, carry over) and attendance (ways of clocking in chosen per client: scan, at the place, remote, app, PIN, fingerprint/face, card, USSD) (2026-12-29)
- [ ] Leave: approval by the line manager; who may take a kind (maternity); different days per grade; leave year other than the calendar year; a holiday added later does not give days back; Sunday holidays move to Monday by hand; an employee is not told when HR enters leave for them
- [ ] Attendance: shifts and rosters; several time zones; how long locations are kept (privacy); readers that only export files need a small connector; live USSD provider not tried; no rate limit on device calls; the duty rosters of education and hospital do not read leave
- [ ] Rest of HR scope: org structure, performance, training, discipline

**Outside apps (a client's own staff app or site, any module)**
Works today: everything goes through the API in `contracts/openapi.yaml`; an app where staff sign in with their ZEN36 user calls `/auth/login` and the "mine" endpoints (`hr/leave/mine`, clocking) with that user's permissions; clock devices and USSD have their own keys. To build (plan "How helpers plug in"):
- [ ] Connected apps: an app gets its own identity and key, only the permissions ticked for it, can be switched off, last use shown, calls limited per minute, its changes logged under its name
- [ ] Acting for an employee when the client's app has its own sign-in: the app sends the staff number, allowed only for "mine" permissions, logged as "app X for E001"; or both use one outside sign-in (`Auth` External mode)
- [ ] Telling other systems: signed webhooks per app (leave approved, clocked in, employee added or left, payslip ready), written in the same transaction (outbox), sent again after a failure, list of what was sent
- [ ] Calls from a browser on another address (allowed origins per client); staff app on a phone: session of 30 idle minutes is too short, push messages
- [ ] A smaller published contract for outsiders with a promise that it does not break, and a test key

**EDMS (edms)**
- [x] Screens (2026-12-24): folders, search, upload, versions, view (PDF, pictures, text only: never a type the file claims itself), keep-until, legal hold, archive; `Attachments` for any record; upload attaches at once; a relative `Edms:StoragePath` is under the app's folder (Development: `App_Data/documents`, not in git)
- [ ] Permissions per folder / per linked record: whoever has `edms.documents.view` also sees files of confidential cases and contracts; log downloads (who read what)
- [ ] OCR and full-text search (pgvector / AI extraction later per plan §11)
- [ ] E-signature hooks; check-out / locking; approval workflow for documents
- [ ] Retention rules by category (auto keep-until) and disposal workflow after retention
- [ ] Other stores (S3 / Azure Blob), encryption at rest, virus scan on upload, clean-up of unreferenced files
- [ ] Integrity check job (re-hash stored files against versions)
- [ ] Rename or move a folder (documents can be renamed and moved); attach a document that is already there to a record; choosing a folder does not show what is in the folders below it; only the newest 200 found
- [ ] Wire other modules' screens to attachments (proc orders, AP bills, HR employees, FA assets, CRM): `<Attachments record=…>` plus a line in `screens/edms/shared.tsx` `recordPages`; done for legal contracts, cases and obligations

**Legal (legal)**
- [x] Screens (2026-12-24): contracts, cases, obligations, reminders, lawyers' fees, files on each. API: `PUT` for waiting contracts, open cases and obligations (migration `legal/004`), `GET legal/choices`, `createdBy`; reminders and fees show only the kinds the user may see; a contract that renews by itself stays in the reminders until its renewal is recorded
- [ ] The reminders' details come in English from the API; a step of a case cannot be corrected
- [ ] Contract templates / clause library, amendments (value or terms change), obligations per contract (SLAs, deliverables)
- [ ] Matter budgets vs fees; fees in foreign currency; fees for matters without a case/contract
- [ ] Case parties/witnesses list, court calendar sync, provisions for litigation (IAS 37 journal) from exposure

**CRM (crm)**
- [x] Opportunities (2026-12-24): without `crm.opportunities.view_all` a user sees only those they own or entered and those without an owner; also in the pipeline and activities
- [x] Changing details of accounts, contacts, open leads, open opportunities and activities; `GET crm/choices`; names in the lists (2026-12-24)
- [ ] Leads, accounts and tickets are still visible to everyone in CRM
- [ ] Change a ticket (subject, priority, contact); take a contact who left off the list; move a contact to another account
- [ ] Make a customer in receivables from an account; sales quotation or order from a won opportunity
- [ ] Unique index on the account name that ignores upper/lower case (the service checks it; two at the same moment could pass)
- [ ] Won opportunity -> Sales quotation/order; create the AR customer from an account (today `customerCode` is typed in, not checked)
- [ ] Case-insensitive unique index on account name in SQL (service checks case-insensitively; the index is case-sensitive)
- [ ] Campaigns (plan.md §6), lead scoring and auto-assignment rules, web-to-lead form, duplicate lead detection
- [ ] E-mail/calendar sync, ticket escalation (a late ticket is told once to whoever has it), business-hours SLA clock
- [ ] Customer portal for tickets; ticket attachments via `Edms.Contracts.IDocumentAttachments`
- [ ] Edit account/contact/lead/opportunity details after creation (only lifecycle actions today); merge duplicate accounts
- [ ] Pipeline in a base currency (FX), forecast by expected close month, win/loss reports

**POS (pos)**
- [x] Permissions (2026-12-24): without `pos.shifts.view_all` a user sees, sells on and closes only shifts in their own name (`pos.shift_not_yours`)
- [ ] Demo roles made before 2026-12-24 lack it: Approver and Read only see no shifts until they get `pos.shifts.view_all` (Approver also `pos.sales.void`); new databases have it
- [ ] The shift list reads every sale of up to 500 shifts to add up totals: slow in a busy shop, needs a summary query
- [ ] Item codes longer than 20 characters (Inventory allows 30) cannot be sold at a till
- [ ] Refunds/returns after cash-up (credit receipt, stock back in), exchanges
- [ ] Use the price lists of Sales (today the till sends the price; `GET pos/tills/{code}/catalog` offers the price last sold for in 90 days), discounts and promotions, barcode lookup
- [ ] Customers on account (sale to an AR customer via `IReceivablesService`), loyalty points
- [ ] Cash drops / pay-outs / float top-ups during a shift; denomination count at cash-up; variance approval above a limit
- [ ] Offline mode proper: device registration, per-device receipt series, sync endpoint for a batch of sales
- [ ] Receipt print/e-mail templates, fiscal device / e-TIMS (KRA) signing
- [ ] Tax per line is rounded per line; per-receipt rounding rule if a tax authority asks for it

**Identity and access (core / iam)**
- [x] `[RequirePermission]` on every endpoint (2026-12-22): ledger, HR, inventory, FA, procurement, sales, POS, CRM, EDMS, legal added; new fin.ar/ap/bank/budgets/setup/periods and pos.view permissions; architecture test `Every_endpoint_needs_a_permission` keeps it so (sign-in-only list: own session/password, own timetable, reporting checks per report, stock create checks per kind)
- [ ] 2FA: TOTP (authenticator app) with recovery codes, `Iam:MfaRequired` per role; SMS/e-mail OTP as an option
- [ ] Biometric / passkeys (WebAuthn: fingerprint or face on the device), as a second factor or password-less sign-in
- [ ] Forgot password by e-mail, IP/terminal restrictions, access-token deny-list on lock (today a locked user keeps a valid access token up to 15 min)
- [ ] Supervision per role per module is all-or-nothing per module; per record type (e.g. only journals) if a client asks
- [ ] (only School, Hospital and Projects filter today; change the text `scope.hint` in the frontend with each module) Branch fields + filtering in modules: add a branch code (checked via `IOrganisation`) to journals, invoices, stock, staff, tills, etc., and filter lists with `ICurrentUser.CanSeeOrgUnit`; reports pass scope to data providers
- [ ] External (OIDC) mode: org scope claims are not added yet (scoped users would see every unit), add them in the claims transformation
- [ ] Staff-first onboarding (user idea 2026-12-21): HR creates the employee; on approval core creates the user (role from job/department, branch scope from the employee's branch) and sends a one-time activation link (hashed token, expiry, single use) to set the password; also used for "forgot password". Needs: `Identity.Contracts.IUserProvisioning` called by hr on approval (idempotent per employee), `POST iam/auth/activate` and an e-mail with the link (`MailMessage.CreateNotice`). Admin-created users stay for clients who don't use HR
- [ ] Notifications (built 2026-12-28: bell, list, own choice, bundled e-mail; `NotificationDispatcher` reads the modules' audit logs, a module lists its `ApprovalNotices` and may register an `IReminderSource`). Left out:
  - [ ] SMS (needs a provider), push to a phone
  - [ ] Approvals outside `ApprovableEntity`: project time and banking access requests
  - [ ] Branches: someone limited to one branch hears of every record they have the permission for
  - [ ] Users of an outside sign-in provider (only users in `iam.users` with roles are told)
  - [ ] Finished or failed scheduled reports
  - [ ] Mail text in other languages; the closed days of a client (reminders use the plain day)
- [ ] Change a user's e-mail address or name (found 2026-12-28: there is no way at all after the user is created)
- [ ] Real mail server: Gmail refused the app password given on 2026-12-28 (535 BadCredentials); a new one goes into `appsettings.Development.local.json` (Mail:Password), then restart the API and "Send again" under Settings > Sent email. When a server closes the connection during sign-in the reason shown is only "connection was closed"
- [ ] SCIM provisioning, cache External-mode permissions
- [ ] Signed licence file for `EnabledModules` (today plain config)
- [ ] Check on PostgreSQL: approval of a role change deletes old rows before flipping is_proposed (unique index)
- [ ] Production: generate the RSA key (`Auth:SigningKeyPath`) and set `Iam:BootstrapToken` via env/secrets, never git

**Documents and downloads (whole system)**
- [x] 2026-12-24, like S24: `<PreviewButton of={() => doc}>` (`src/components/documents`) shows a PDF and a spreadsheet, then downloads PDF, Excel or CSV. A `Doc` (`src/lib/documents`) says what is in it; pdfmake and exceljs make the files in the browser, fetched only when a preview opens. New document: write a `papers.ts` builder in the module's screens folder; `markOf` prints NOT APPROVED, REJECTED or CANCELLED across it
- [x] On every `DataTable` list to search (the rows found), `StatementTable` with `period`, reports and report runs (made from the stored CSV), invoices, bills, receipts, payment vouchers, customer and supplier statements, journals, bank entries, sales and purchase orders, delivery notes, goods received notes, stock documents, payslips, payroll, till slips, shift reports
- [x] 2026-12-24 Letterhead: logo, name, address, contacts and KRA PIN (`iam.company_details`, `GET/PUT iam/company`; Settings, Organisation, the company's menu). Asked at every preview. `PictureField` shrinks a chosen picture in the browser
- [x] 2026-12-28 E-mail: `<EmailButton of to mark>` beside the preview on customer invoices, receipts, statements, sales orders, delivery notes and purchase orders; not on a paper that is pending, rejected or cancelled (checked by the screen, the server cannot tell). Queue `iam.mail_messages` (`iam/mail`, `core.mail.send`, `core.mail.view` = everyone's), sent by `MailWorker` with 5 tries, kept with its PDF; Settings, Sent emails. Set up in the settings file, section `Mail` (STARTING.md); in Development it only writes files. Customers and suppliers have an `email`; "How to pay" on unpaid invoices and customer statements
- [ ] E-mail, left out: not tried with a real mail server (only a fake one in the tests); port 465 (needs another mail library, so a package); several documents in one mail; payslips (employees have no address), quotations, supplier payment advice; the message in the client's own words (a template); HTML mail; bounces that arrive later; old messages are never cleaned up (each holds its PDF); the sender's own copy
- [ ] A database seeded before 2026-12-28 has demo roles without `core.mail.send` (accountant, sales manager, salesperson); added on the office `zen36_dev`
- [ ] eTIMS number and QR code on the invoice; own details per branch; the client's colours; changing the details needs no second person (like the rest of Organisation, but it is in the audit log); Excel and CSV files have no letterhead
- [ ] The Java backend has no `iam/company` and `iam/mail` yet (papers then print without a letterhead and cannot be e-mailed), and its customers and suppliers have no `email`
- [ ] A list's file does not name the filters chosen beside the search box; lists loaded in parts hold only the rows loaded so far (the file says so)
- [ ] No PDF above 3,000 rows; no statement above 1,000 documents or receipts; all payslips of a run in one PDF; scheduled PDFs (need an engine in the backend); no paper for sales invoice matches, supplier invoice matches, tax returns, assets and projects beyond their lists

**Reporting (rpt)**
- [x] Screens (2026-12-24): catalogue of every module's reports, run on the screen, preview and download, earlier runs, schedules in the user's own time with days that move along. A schedule stops when its owner may not sign in any more and sees only the owner's branches; month tokens (`@prevMonth`, `@prevMonthYear`) for the tax reports; schedules can be changed by their owner
- [ ] Screens: codes such as project, exam or payer are typed, not picked; a schedule cannot be deleted, only switched off; "today" in the backend is the UTC day (before 03:00 in Kenya that is yesterday); a database seeded before 2026-12-24 lacks `rpt.schedules.manage` for its accountant (added on the office `zen36_dev`)
- [ ] Excel (ClosedXML) and PDF (Gotenberg/QuestPDF) engines; per-client templates (`reports/templates/`); golden-file tests per engine
- [ ] Reports from the other modules (aged AR/AP, stock valuation, payroll register, depreciation schedule, POS Z report, CRM pipeline)
- [ ] `reporting` schema views on a read replica; row-level scope (branch/department) in data providers
- [ ] Deliver scheduled output by e-mail and into EDMS (today: stored run + download); retention/clean-up of old files
- [ ] Background jobs with progress for big reports (today every run is synchronous); BI dashboards (Superset) with signed embed tokens

**Healthcare (hms)**
- [x] Screens (2026-12-24, `src/screens/hospital`): patients (own page with covers, visits, files), appointments by day, queue and vital signs, visit (notes, diagnoses, orders, charges; summary on paper), laboratory and imaging (a second person confirms), pharmacy with stock, wards and beds, billing and claims, set-up. API: `hms/choices`, corrections of payers, services (income account too), wards and patients, automatic patient numbers (P0001), visit history, in bed now, billed visits; a visit shows only what the user's permissions allow (notes only to `hms.clinical`), and a read-only user can no longer move a visit
- [ ] Screens: changing the payer of an open visit; moving an appointment (cancel it and book again); what was finished today in the laboratory and pharmacy; changing a service's department or item and a ward's gender; people are shown by user name in notes, vital signs and results; the PDF of a claim list has no totals per payer
- [ ] An appointment's day is the UTC day: one before 03:00 in Kenya shows on the day before
- [ ] Services are charged when they are ordered, medicines when dispensed: an order that is never done stays on the bill unless it is cancelled (the screens say so before discharge and billing)
- [ ] A visit is closed when it is billed, before its invoices are approved in receivables; if they are rejected the visit cannot be billed again
- [ ] A database seeded before 2026-12-24 lacks the users `reception`, `nurse`, `labtech`, `pharmacist` (`seed-demo` adds them)
- [ ] `PUT visits/{no}/pre-auth` takes the number as `?number=` and silently ignores a JSON body; take a body like the other writes
- [ ] Nursing: medication administration record (MAR), nursing notes and care plans, fluid charts; doctor's ward rounds
- [ ] Theatre (bookings, procedures, anaesthesia notes), maternity (antenatal, delivery, newborn), dental, optical, physiotherapy
- [ ] Deposits and advance payments at admission, interim bills, a cashier desk with receipts (today receipts in AR), credit limits per payer, waivers/discounts with approval
- [ ] Claims: SHA/insurer APIs (e-claims, eligibility checks, pre-auth requests), claim rejections and resubmission, remittance matching to AR receipts; smart-card/biometric member verification
- [ ] Lab: reference ranges per test, panels with parameters, specimen tracking and barcodes, analyser interfaces (HL7/ASTM); radiology reports with images (PACS/DICOM)
- [ ] Pharmacy: prescriptions with dose/frequency/duration, drug interactions and allergies, returns to stock, controlled-drug register, expiry by batch (needs `inv` batches)
- [ ] MOH reports (MOH 705/717, KHIS/DHIS2), notifiable diseases; ICD-10 code list (today free codes with a format check)
- [ ] Patient portal, telemedicine, SMS/email reminders (needs notifications); HL7 FHIR API; merging duplicate patients
- [ ] Visit numbers per branch, doctor-specific consultation fees, packages (e.g. maternity package price), staff linked to `hr`/`iam` users (today free-text clinician)
- [ ] Correcting a wrong diagnosis (today it stays; add another primary), cancelling a billed visit (credit in AR)

**Projects (prj)**
- [x] Screens (2026-12-24): projects with tasks, team, milestones, time, costs and invoices; own time; approvals; billing with a preview; forms get customers, accounts, tax codes and people from `prj/choices`, so nobody needs ledger or user permissions
- [ ] Take someone off the team (now: only their role and rates change); delete a task (now: close it); undo a reached milestone
- [ ] A project invoice that is rejected in receivables still counts as billed, and its hours cannot be billed again
- [ ] Hours the manager adds for someone else do not show under the manager's own "Time": that person sends them
- [ ] Weekly timesheet grid, timer; project reports screen (`prj.reports.view` has no screen)
- [ ] Demo users `manager` and `member` are not in the Java backend's demo levels; an existing `zen36_dev` gets the users from `seed-demo`, but the two demo projects only on a new database
- [ ] Feed costs automatically: procurement bills, inventory issues and payroll calling `IProjectCosting` (contract built, callers not wired); a project dimension on GL journals in `fin` for project P&L in the ledger
- [ ] WIP accounting entries (accrue unbilled revenue / capitalise costs) and revenue recognition by % complete
- [ ] Sub-tasks (WBS hierarchy), task dependencies and Gantt dates, resource planning and capacity
- [ ] Timesheet weeks (submit a week at once), leave/holidays from `hr`, approval through the shared approval settings, reminders (needs notifications)
- [ ] Budgets by cost type and revisions with approval; purchase commitments (open POs) against budget
- [ ] Retentions on milestone invoices, progress billing by % complete, credit notes for a project invoice, multi-currency projects
- [ ] Team members linked to `iam` users / `hr` staff (today free-text user names)

**Banking (bnk)**
- [x] Screens (2026-12-24): access per person, comparison with HR, access requests (approve, reject, send, send again), daily GL totals (import from a file or cells, choose missing accounts, post, remove), mapping of jobs, branches and accounts. API: choices, remove a map or a day not posted, retry a failed request, journal id on a day (migrations `bnk/003`, `bnk/004`)
- [ ] A rejected request comes back at every comparison with HR; comparing and sending are started by hand (no schedule)
- [ ] One person with both the import and the post permission can import and post a day alone (no second person)
- [ ] The journal and the day are saved separately: if saving the day fails after the journal is posted, removing and importing that day again would meet the old journal
- [ ] A posted day shows today's account mapping, not the one it was posted with; reasons for people left out and errors of core banking come in English from the API
- [ ] Real gateway adapters per core banking product (T24, Flexcube, Finacle, BR.NET, Craft Silicon cores): API or file drop (CSV/SFTP) for user admin; read back the core's user list to reconcile (today our register is trusted)
- [ ] Automatic GL fetch from core banking (scheduled job, file formats per product) instead of the import API; reconciliation report of core totals vs ledger balances per account
- [ ] Scheduled sync and process jobs (today API calls), same-day leaver alerts (needs notifications), dormant-user and password-age reports from the core
- [ ] Periodic access recertification (managers confirm their staff's roles), segregation-of-duties rules (role pairs no one may hold), temporary/acting roles with an end date
- [ ] HR employee branch field (today branch comes from the department org unit or the default); link ERP `iam` users to staff so leavers lose ERP access too
- [ ] Bank-specific setup template (chart of accounts, posting rules, roles, wording) and regulator reports (CBK) fed from the ERP side

**Tax (tax)**
- [x] Screens (2026-12-24): filing calendar, returns (prepare, file, pay, the invoices behind a VAT return), certificates that can be voided, eTIMS queue, taxes we file with a first month. A draft whose books changed cannot be filed before it is prepared again
- [ ] Screens: paying a return posts nothing to the ledger (enter a journal or bank payment too); a filed return cannot be corrected, only a warning shows that its month changed; the eTIMS mode is in the settings file, no screen (our own PIN is on the settings screen since 2026-12-25); no print; a database seeded before 2026-12-24 has no demo taxes, and its accountant role lacks the certificates, set-up and eTIMS permissions (both added on the office `zen36_dev`)
- [ ] Live eTIMS: KRA OSCU/VSCU integration (device initialisation, item codes and classification, signing, QR on invoices), purchase invoice validation from eTIMS, credit notes; today Off or Simulate only
- [x] PAYE/NSSF/SHIF/AHL/NITA start from what payroll owes (2026-12-29)
- [ ] A prepared payroll return does not warn when payroll changed after it; `NITA` is missing where the usual taxes were added before 2026-12-29 (add them again)
- [ ] iTax upload files in the exact VAT3/WHT templates (today rpt CSV with the same columns), annual income tax and installment tax, amended returns, penalties and interest
- [ ] Due dates moved for weekends/public holidays (today the plain day)
- [ ] Withholding deducted automatically on AP payments (rates per supplier/service) and posted to a WHT payable account; WHT received matched to AR receipts
- [ ] Input VAT time limit (claim within 6 months), excluding purchases without PIN, multi-company / branch PINs
- [ ] Other countries (Uganda EFRIS, Tanzania VFD...) as swap-in gateways and obligation sets

**Education (edu)**
- [x] Screens (2026-12-24): set-up, students (admit, move, leave, move everyone up, fees, extras, files), class register and summary, exams with mark sheets, combined results, merit list, report card, fees (per grade range, copy, bill, bursaries), duty rosters, boarding with exeats, timetable (made, moved, published, cover). API: `GET edu/choices`, changing terms/grades/classes/subjects/exams, lists of rosters, timetables, fee structures and billed students, one exam with its mark sheets, removing what was never used (migration `edu/010`)
- [ ] Screens, left out: report cards one at a time (no whole class), marks pasted from a spreadsheet, exeats that are over (only who is out now), renaming a dormitory, removing a teacher from a subject (only another one) or a grading scale, a teacher's own week needs `edu.students.view`, a lesson outside the plan by another teacher; moving everyone up can be done at any time of the year (the dialog says who graduates)
- [ ] Duty roster: read teachers' leave from `hr` (today away dates are passed in), weekend/boarding duty slots, duty types (gate, dining, games) with their own counts
- [ ] Boarding: a boarder becoming a day scholar after billing is not credited (do it in AR; top-ups only add); dormitory masters/matrons, room inspections, sick bay
- [ ] Timetable: rooms/labs (room clashes), double periods, period times and breaks, a teacher's preferred/free periods as soft rules, editing requirements and unavailability after creation (today: new timetable), departments as their own list (today free text on subjects), cover from `hr` leave automatically
- [ ] Fees: credit notes from edu when an item/bursary changes after billing (needs an AR credit contract), bursaries over several terms or a year, automatic sibling discount by guardian, balances and payments in the fee statement (needs an AR balance contract), family statements, clearance before promotion, bus routes as their own list with pickup points
- [x] Kenyan tax and filing: moved to the `tax` module (built 2026-12-22; its gaps under "Tax (tax)"); school fee invoices are posted AR invoices, so they reach VAT schedules and the eTIMS queue
- [ ] Payroll for private schools and non-teaching staff: already in `hr`; link teachers (`StaffNo`) to `hr` employees through an `Hr.Contracts` lookup (today free text)
- [ ] School stores (books, food, uniforms): already `inv`; issue to students charged to their AR account
- [ ] Applicant pipeline before admission (apply, interview, offer), documents in EDMS, CBC/8-4-4 competency (rubric) grading besides percentage scales
- [ ] Per-subject out-of per exam, subject positions on the merit list, KCSE-style mean grade from points, selected best-N subjects
- [ ] Teaching assignments per term (today per year: a mid-year change credits the whole year to the new teacher); attendance per lesson (today one daily register), absence alerts to guardians; parent portal APIs; result slips as PDF in bulk; SMS results to guardians (needs notifications)
- [ ] Reports filter by campus scope (today slips/merit list/students list do; reports show every stream)

**Java backend (backends/java)**
- [x] Maven wrapper, migration runner (same contract and checksums as .NET; fresh Java-built DB identical to .NET-built), dev sign-in + `@RequirePermission`, problem+json, audit stamps + `audit_log`, UUID v7 ids (2026-12-22)
- [x] Ledger: accounts, fiscal periods, journals post/get/reverse; `LedgerApiTests` (MockMvc, throw-away DB)
- [x] Sign-in port (2026-12-22): login, RS256 tokens (same claims, issuer, audience, key id; `zen36.auth.signing-key-path` = .NET `Auth:SigningKeyPath` makes tokens work on both), JWKS, refresh rotation + reuse detection, idle/session limits, logout, lockout, password rules/history/expiry/change, `/iam/me`, security events; .NET password hashes verify in Java; `IdentityApiTests`
- [x] Identity admin (2026-12-23): bootstrap, users, roles, maker-checker, lock/unlock, disable, reset, sessions, permission and security-event lists, org units and branch scope (`org_unit` claim), `Organisation` contract, demo users (`seed-demo`, users and roles only); `IdentityAdminApiTests`
- [x] Permission architecture test (2026-12-23): `ArchitectureTests` (every endpoint has `@RequirePermission` with a permission some `modules/*.json` declares)
- [x] Rest of ledger (2026-12-23): currencies, rates, tax codes, posting rules + post by rule, AR, AP, cash and bank with reconciliation, budgets, statements, year-end, contracts for other modules (`ledger.contracts`); all 136 identity + ledger routes compared with .NET: same path, permission and success code
- [x] Audit JSON (2026-12-23): written by a Hibernate listener (`AuditLog`), full values on create, changed ones on update, like EF
- [ ] Ledger reports in the `rpt` catalogue (`LedgerReportSource`, `IReportSource`): comes with the Java `rpt` module
- [ ] `seed-demo` business data in Java (needs every module; use `Zen36.Host seed-demo` on the shared database)
- [ ] Every other module (hr, inv, fa, proc, sales, pos, crm, edms, legal, rpt, tax, edu, hms, prj, bnk)
- [ ] Shared contract test suite: run the same HTTP checks against .NET (5080) and Java (5081)
- [x] .NET maker-checker self-approval fixed (2026-12-23): editing only the child rows of someone else's Pending record (role permissions, user roles, posting rule lines, budget lines) now makes the editor the maker (`ApprovableEntity.TakeEdited` + save interceptor), so they cannot approve it; `MakerCheckerApiTests`
- [ ] .NET, by reading only (not proven): `Employee.SetPayItems` replaces pay items without an `audit_log` row (only child rows change, and `Employee` has no maker-checker), so who changed someone's pay items is not recorded
- [ ] .NET, by reading only (not proven): two simultaneous reversals of one journal can both post (`JournalService.ReverseAsync` does not lock the original); Java locks it
- [ ] Not tried on this PC: the Java server on a real port (the tool sandbox blocks loopback sockets; tests use MockMvc in memory)

**Frontend**
- [x] Installed with npm (2026-12-23; `package-lock.json`, pnpm dropped); `contracts/openapi.yaml` was not valid YAML (31 unquoted texts), fixed, types generate
- [x] Own component set (`src/components/ui`), 15 colour skins + any picked colour, light/dark/device mode, phone and tablet layouts, `/settings/appearance`, `/design` gallery; home, accounts and journal pages moved onto it
- [x] Screens as tabs (2026-12-23, idea from S24, its gaps N17 and N20 avoided): `src/components/workspace`, `src/lib/screens.ts`; kept alive while hidden, unsaved dot, ask before closing or reloading, limit 12/6, scroll per tab
- [x] Tabs, menu folding and favourites are per user (2026-12-23)
- [ ] Tabs: typed work does not survive a reload (drafts); search box for the menu when there are many screens
- [x] Collapsible module menu (2026-12-23): groups, folding sections, several open and remembered, favourites, icon strip, Ctrl+B, Ctrl+K search, phone drawer; 90 planned screens listed for development only
- [x] Per-client set-up (2026-12-23, `modules/README.md`): modules, order, entries per module (`Licensing` + `Menu`), served by `/system/modules`. **Fixed on the way:** a client's shorter `EnabledModules` was merged with the default list, so it got modules it had not bought; a module without one it needs crashed with an unreadable error
- [x] Login (2026-12-23): httpOnly session cookie, renewal in `src/proxy.ts`, sign-in page (S24 layout, demo users), forced and own password change, sign out, sign-in box over the page when the session ends, menu per role (`needs` in `screens.ts`)
- [ ] `Menu:Screens` is not a lock (permissions are). Java has no `/system/modules` yet
- [ ] Login: forgot/reset password, first administrator page, OIDC button, a page with your own sessions (sign out elsewhere)
- [ ] Login: the backend sees the frontend server's address, not the user's (security events, rate limits): pass it on and trust it only from the frontend
- [ ] Login: several frontend servers need sticky sessions (`renew.ts` remembers renewals in memory); uploads through the BFF stop at Next's 10 MB proxy limit
- [ ] Colour and light/dark are kept per browser, not per user
- [ ] Skin, mode, open menu parts and favourites are kept per device (cookie), not on the user's account; needs a user-settings endpoint
- [ ] `npm audit` not looked at; many packages in `package.json` are not used yet (charts, PDF, Excel...)
- [ ] Component tests (only the skin contrast test so far) and Playwright flows
- [x] General ledger screens (2026-12-23): journals (list, filters, one journal, reverse), fiscal periods (add, close, reopen); new `GET /ledger/journals`
- [x] Receivables screens (2026-12-23): customers (add, edit, activate), invoices and receipts (enter, approve, reject), aged receivables. Invoices, bills, receipts and payments in the API now say who entered them (`createdBy`, `createdAt`); the Java port has none of these endpoints yet
- [x] Payables screens (2026-12-23): suppliers, bills (with the supplier's own invoice number), payments, aged payables. Same screens as receivables (`src/screens/ledger/trade/`), told apart by a `Side`
- [x] Cash and bank screens (2026-12-23): bank accounts, bank entries (money in, money out, transfer), reconciliation (import, match by hand or automatically, enter a line in the books, undo, remove). Backend fix: a reconciliation of an earlier day now counts items matched after it as open
- [x] Reports, budgets, year-end and set-up screens (2026-12-23): trial balance, profit and loss, balance sheet, budgets (even or by month, against actual), year-end close, tax codes, currencies and rates, posting rules. **Finance is complete (23 of 92 menu screens).** Screens now lie in one folder per module (`src/screens/ledger/...`). Backend: `changedBy` on budgets, rules, tax codes and rates; budget actuals no longer fall to 0 after the year is closed
- [x] Users and roles screens (2026-12-23): users (add, change roles, approve, reject, lock with a reason, unlock, disable, reset password, sign out everywhere, sign-ins and security), roles (permissions per module, what a change adds and removes). The API now says who made the waiting change (`changedBy`, not in the Java answers yet)
- [x] Organisation and security events screens, branches per user (2026-12-23): company, branches and departments as a tree (add, rename, switch off and on), everyone's security events by period and kind, "What a user may see" on the user's page. API: `branches` in `/iam/me` (Iam:Branches; the screens hide branches when off), `from`/`to` on security events, event `Enabled`; .NET and Java
- [x] Procurement screens (2026-12-23): purchase orders (new, approve, close, cancel; views still to receive, late, received but not invoiced), goods receipts (part receipts, post again when stock refused), supplier invoices matched at the order price into an AP bill. API: `createdBy`/`createdAt` on orders and receipts; an order closed early can still be invoiced for what came in (Sales the same)
- [x] Correcting documents that wait for approval (2026-12-28): customer invoices, receipts, supplier bills, payments, bank entries, purchase orders, sales orders, stock documents. `PUT` on each (same permission and checks as a new one), number kept, waits again, whoever corrected it cannot approve it; an approval of an older version is refused (`changedAt`, `audit.changed_since_seen`); the audit log keeps the old lines; documents made by another module (`source_module`) are not corrected here. Frontend: `components/documents/correct.tsx` (`CorrectButton`, `useDocumentForm`), addresses `.../:id/correct`
- [ ] Correcting: goods receipts, deliveries, asset runs, changes and disposals, and payroll runs can still only be rejected; no "send back" for documents; two people correcting at once: the last save wins (only decisions check the version); a rejected bill still blocks its supplier invoice number; no screen shows the older versions (they are in the audit log); Java has no correcting endpoints
- [ ] Procurement: search beyond the newest 500, a demo user for purchasing (a buyer also needs `fin.ap.view` and `inv.stock.view` for the lists to choose from)
- [x] Inventory screens (2026-12-23): items (own page with stock per warehouse and stock card), warehouses, stock documents (receive, issue, move, count; approve, post again), balances, reorder list. API: `createdBy`/`createdAt` on stock documents, `documentId` on moves, `GET inv/accounts` (account names for people without the ledger; `Ledger.Contracts.IAccountList`)
- [ ] Inventory: print a count sheet or document, make a purchase order from the reorder list with its items filled in, search beyond the newest 500 documents, item categories, barcode, batches and expiry dates, balances as at a past date, stock per branch
- [x] Sales screens (2026-12-24): sales orders (new, approve, close, cancel; views still to deliver, late, delivered but not invoiced), deliveries (part deliveries, what is in stock beside each line, post again), invoices from deliveries into Receivables. API: sales orders are numbered `SO-` (were `PO-`), `createdBy`/`createdAt` on orders and deliveries. Order form and close/cancel shared with Procurement (`components/orders`)
- [ ] Sales: an own income account per stock line (the form uses one for all; the API can), search beyond the newest 500
- [x] Point of sale screens (2026-12-24): Sell (open a shift, tap/search/scan items, last price and tax filled in, stock left, split payment, change, receipt), shifts (cash-up without showing what is expected, short/over, post again, void a sale), tills, payment methods
- [ ] Point of sale screens: names of the ledger account and warehouse need `inv.stock.view` as well as `pos.setup.manage`; the ledger journal is shown as a number, without a link
- [x] Fixed assets screens (2026-12-24): register with totals, new asset (also taken on from an old register), depreciation to come, moves, additions/revaluations/write-downs, disposals with gain or loss, depreciation runs month by month with a preview, categories; journals and post again
- [ ] Fixed assets screens: no print or export of the register, no attachments; a waiting run, change or disposal can only be rejected, not corrected; the "Changes in value" tab reads all disposals and adjustments; a database seeded before 2026-12-24 needs accounts 1590, 3200, 6500, 6590 and `fa.` on the Accountant role added by hand (done on the office `zen36_dev`)
- [x] HR and payroll screens (2026-12-24): employees (own pay items, payslips), pay items with dated rates and tax bands, payroll run with a preview, approval, post again, payslip to print; correcting a pay item's name/accounts and a hire date
- [ ] HR and payroll screens: a wrong rate cannot be corrected (only a later one added); a waiting run can only be rejected; anyone with `hr.employees.view` sees salaries; one payslip printed at a time; the lists show at most 120 runs; a database seeded before 2026-12-24 has no demo pay items or payroll (added on the office `zen36_dev`)
- [ ] The browser tab says "Employee" instead of the person's name after a reload (seen on record pages; the tab in the app is right)
- [x] CRM screens (2026-12-24): accounts, leads, opportunities, pipeline, activities, tickets
- [x] Legal and Documents screens (2026-12-24)
- [x] School and Hospital screens (2026-12-24)
- [x] Settings screen (2026-12-25), so every planned screen is built. A module declares what a client may change (`IModule.Settings`, words in `en.json` as `settings.item.<key>`; unit tests check both); everything else stays in the settings file on purpose (secrets, paths, gateway and eTIMS modes, rounding, code prefixes and fee currencies that existing records rely on). Changes are rows in `iam.setting_changes`, maker-checker (`core.setting`, permission `core.settings.approve`), laid over the file by `SettingsLoader` at once and every minute (other copies of the API). New options class: `ConfigureLive` when a class takes `IOptions<T>`; new approvable record: add `Setting.Approval(X.RecordType)` to its module
- [ ] Settings: .NET only (Java has the permission, not the endpoints); lists (exempt tax codes, allowed file types), licensed modules and menu order stay in the file; no setting per branch; changing the goods-received or fees-owed account does not move what is on the old one; a database seeded before 2026-12-25 has an approver role without `core.settings.approve` (added on the office `zen36_dev`)
- [ ] Security events: more than the newest 1,000 of a period, export to a file. Organisation: a unit cannot move to another parent
- [ ] Users and roles: correct a user's name or email and a role's name (no endpoint), `changedBy` in Java
- [x] Maker-checker gap closed (2026-12-23, .NET and Java): `maker` column on all 22 approvable tables, set when a record is added or edited (`MarkEdited`), not by other changes. Approval is refused to the maker and to whoever last changed the record; `changedBy` in the API is the maker, also once decided. New approvable table: add `maker`
- [ ] Finance screens: open an account's journals from a report, print and export, a second period to compare, copy last year's budget, try a tax code on an amount
- [x] Set-up records and budgets now keep who entered them once decided (`maker`, above). Empty on records decided before 2026-12-23: the audit log has it
- [ ] Year-end: `Ledger:RetainedEarningsAccountCode` is empty by default and the demo data has no such account, so the screen says so until both are set
- [ ] Java port: lacks `changedBy`; check whether its budget actuals also leave out year-end journals
- [ ] Cash and bank: lists stop at the newest 1000; integration tests on a domain PC may need `;Gss Encryption Mode=Disable` in `ZEN36_TEST_DB` (see .NET start-up below)
- [ ] Payables: attach the supplier's invoice, send a payment advice, debit notes, pay several suppliers at once, use a leftover advance later (no backend for these yet); bill and payment lists stop at the newest 1000
- [ ] .NET start-up on a domain PC can fail with "The operation has timed out" while the domain controller is slow (Npgsql tries GSS encryption first). Works with `;Gss Encryption Mode=Disable` in the local connection string; decide whether to make it the default
- [ ] Receivables: credit notes, use a customer's leftover credit later (no backend for these yet)
- [ ] Receivables: invoice and receipt lists stop at the newest 1000 (page them on the server like journals); amounts in backend messages show 4 decimals ("50000.0000")
- [x] One "waiting for my approval" list across modules (2026-12-29)
- [ ] Waiting list: approve or reject several from the list; what was sent back to me; someone who stands in for an absent approver; at most 200 per kind are read; an approver whose own leave was entered by HR sees it although they may not decide on it; someone limited to one branch sees every branch (as with notifications)
- [ ] Java: `GET /ledger/journals`, and sourceModule / postedBy / postedAt / reversedByJournalId on a journal (contract has them)
- [ ] Journals: export, print, running balance per account (account statement); search on description has no text index yet (slow on millions)

**Planned modules (user questions 2026-12-21)**
- [x] `tax`: built 2026-12-22 (v1; gaps under "Tax (tax)")
- [x] `prj`: built 2026-12-22 (v1; gaps under "Projects (prj)")
- [x] Banking pack: built 2026-12-22 (v1; gaps under "Banking (bnk)")

**Staff tickets (`desk`, asked by the user 2026-12-24, built 2026-12-28).** Tasks between colleagues; tickets of customers stay in the CRM.
Decided by the user: a late ticket goes to a person named per category; time limits count working hours only. Chosen by us: a
deleted ticket disappears but its history stays in the database (only open tickets can be deleted); files up to 50 MB (setting);
a solved ticket closes by itself after 7 days (setting); whoever made, has, had or stands behind a ticket sees it, all with
`desk.tickets.manage_all`.
- [x] Ticket with number, severity, status, owner, assignee; settings per severity; working hours and closed days; late marking and escalation; passing on; activity; comments and files (pictures and videos shown in place); edit and delete by the owner; notifications; ranking per person and the report `desk.performance`
- [x] Stages per client (asked by the user 2026-12-28; `desk/003`): own names, order, more or fewer of them, on Ticket set-up. Each has a fixed meaning (new, assigned, in progress, reopened, solved, testing, closed); deadlines, news and ranking go by the meaning, never by the name. Testing stops the time but does not close by itself; a failed test goes back to who solved it and counts as reopened
- [ ] Stages: a forced order (only the next stage allowed), who may move to which stage, other stages per category, time spent per stage in the ranking, a notice for moves between stages, choosing the tester in the same step (today: Pass on)
- [ ] Following a ticket (tagging people) without being assigned
- [ ] "Waiting for someone else": a stage can be named so, but the clock runs on while the assignee waits
- [ ] Comments cannot be edited or deleted; no search in descriptions and comments
- [ ] The list stops at the newest 1000 tickets (page it on the server like journals)
- [ ] Assigning to a team or department; a ticket made from another module's record
- [ ] Working hours per branch; countries with summer time (`Desk:UtcOffset` is fixed)
- [ ] Files are not in Documents (`edms`) and are not scanned for viruses; those of deleted tickets are kept
- [x] The same roles in an existing database do not get `desk.*` by themselves: given to the demo roles in `zen36_dev` (2026-12-29); any other old database: on the Roles screen

**Cross-cutting**
- [x] Demo users for Development: `Zen36.Host seed-demo` (9 levels, password 123456; STARTING.md "Test data")
- [x] Demo business data in `seed-demo` (`DemoDataSeeder`, through the API; STARTING.md table)
- [ ] Demo data not seeded yet: fee structures, exams, purchase/sales orders
- [ ] Permissions on approve/reject once roles exist (TODO(auth) in services)
- [ ] Outbox/event bus to replace the idempotent cross-module posting stand-in
- [x] Integration tests, migrations and triggers on PostgreSQL: every module, 51 tests (2026-12-22, `docs/TEST_LOG.md`)
- [ ] Integration tests not yet covering: branch maps with `Iam:Branches` on, timetables and duty rosters, appointments → visit, credit notes, year-end close, external OIDC mode

## History
- 2026-12-15: plan.md, references cloned + de-gitted, .gitignore, Claude setup (CLAUDE.md, .claude/).
