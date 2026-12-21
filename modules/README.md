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

Dev licence: `backends/dotnet/src/Zen36.Host/appsettings.json` → `Licensing:EnabledModules`.
Signed entitlements come later (plan.md §6, "How locking and unlocking works").
