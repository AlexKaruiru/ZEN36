# Starting ZEN36

Read this first on any PC. Design: `plan.md`. Rules for Claude: `CLAUDE.md`. Where we stopped:
`.claude/notes/STATE.md`. Test results per PC: `docs/TEST_LOG.md`.

## What ZEN36 is (short)
A modular ERP for schools, hospitals and banks (banks: back office only, never core banking).
One **Next.js** frontend with a BFF, over **interchangeable backends** that share one OpenAPI contract.
**.NET 11** and **Java (Spring Boot 4)** answer the same on every route. **PostgreSQL 18** first. Modules are switched
on per customer by licence; the backend enforces it.

## Where things are

| Folder | What |
|---|---|
| `plan.md` | The design |
| `docs/` | Guides, pitch, benchmark, road to 80%, test log. Start with `docs/SYSTEM_OVERVIEW.md` |
| `contracts/openapi.yaml` | The API contract of all modules |
| `backends/dotnet/` | ASP.NET Core modular monolith: Host, shared code, 18 modules, tests |
| `backends/java/` | The same in Spring Boot, with its own tests |
| `frontend/` | Next.js 16, React 19, Tailwind 4, with a BFF |
| `db/postgres/` | The schema as plain SQL migrations, used by both backends |
| `infra/` | PostgreSQL in Docker for development |
| `modules/` | One manifest per module: what it needs, its permissions |
| `tools/` | `zen.ps1` (build, test, migrate, run), `backup.ps1` and `restore.ps1` |
| `.claude/` | Rules, agents, skills and notes for Claude |

**Shared layer** (`Zen36.SharedKernel` + `Zen36.Infrastructure.Common`):
- **Database schema = plain SQL files** shared by both backends, applied automatically by a small runner
  (advisory lock, checksums, `<schema>.schema_migrations`). A model change → `zen.ps1 migration <Module> <Change>`
  writes the SQL from the EF model; `zen.ps1 test` fails if a model change has no SQL. Details: `db/postgres/README.md`.
- Base-class ladder: `Entity` → `AuditableEntity` → `SoftDeletableEntity` → `ApprovableEntity` (maker-checker).
  Which one to pick: `backends/dotnet/src/Zen36.SharedKernel/Auditing/README.md`.
- Audit is automatic: an EF Core interceptor stamps who/when and writes old/new values to each module's
  `audit_log` in the same transaction. No signed-in user → the save fails.
- `Result`/`Error` with stable codes → ProblemDetails. Licensing: unlicensed modules have no routes.

## This PC vs other PCs

| Can it… | This PC (first PC) | A full dev PC |
|---|---|---|
| Build .NET + run unit/architecture tests | **yes** (NuGet works) | yes |
| Generate SQL migrations from model changes | **yes** | yes |
| Run integration tests | yes: local PostgreSQL 19 (since 2026-12-22) | local PostgreSQL or Docker |
| Run PostgreSQL / psql | yes: PostgreSQL 19, DBs zen36_dev and zen36_test | Docker or local PostgreSQL 18+ |
| `npm ci` / run the frontend | yes (since 2026-12-23) | needs Node 22+ and npm access |
| Build Java | yes: JDK 25 (since 2026-12-22), `backends/java/mvnw.cmd verify` (Maven via wrapper) | JDK 25 |

Run `.\tools\zen.ps1 check` on any PC to see what it can do. Record every run on another PC in
`docs/TEST_LOG.md`.

## Runbook for a full dev PC (do in order, tick in TEST_LOG)

0. **New PC, before the first clone:** `git config --global core.longpaths true` (the history still holds long paths).
1. `git pull`, then `.\tools\zen.ps1 check`.
2. **Database:** `copy infra\.env.example infra\.env`, then
   `docker compose -f infra/docker-compose.yml --env-file infra/.env up -d`
   (or install PostgreSQL 18 and create user `zen36` / password `zen36_dev` / database `zen36`, then run
   `db/postgres/000_bootstrap.sql` as superuser).
3. **Backend:** `.\tools\zen.ps1 build`, `.\tools\zen.ps1 test`, then `.\tools\zen.ps1 test-all` (integration: local PostgreSQL via git-ignored `tests/Zen36.IntegrationTests/appsettings.Test.local.json` or `ZEN36_TEST_DB`, login with CREATEDB, each test class gets a throw-away database; else Docker). The API reads `src/Zen36.Host/appsettings.Development.local.json` (git-ignored) for the dev database.
4. `.\tools\zen.ps1 migrate` (applies `db/postgres/migrations`), then `.\tools\zen.ps1 run` → open
   http://localhost:5080/scalar. (`run` in Development also applies pending migrations on startup.)
   Try: create accounts `1000` Asset and `4000` Income, post a balanced journal, post an unbalanced one (expect 422
   with `code: ledger.journal_unbalanced`), reverse one, reverse it again (expect 409).
5. **Database checks** in psql: `\dt ledger.*`; `SELECT * FROM ledger.schema_migrations;` (2 rows); run `db/postgres/reporting/v_trial_balance.sql`;
   `SELECT SUM(total_debit) - SUM(total_credit) FROM reporting.v_trial_balance;` must be 0;
   `UPDATE ledger.journal_lines SET debit = debit + 1;` must fail; `SELECT * FROM ledger.audit_log;` shows the changes.
6. **Frontend:** `cd frontend`, `copy .env.example .env.local`, `npm ci`, `npm run dev` → http://localhost:3000. Check: menu shows Finance; accounts list; post a journal;
   an unbalanced journal shows the backend's error. Then `npm run typecheck`, `npm run lint`, `npm test`, `npm run build`
   (or `.\tools\zen.ps1 front`).
7. **Java:** `cd backends/java`, `.\mvnw.cmd verify` (modularity test + ledger API tests on PostgreSQL; see `backends/java/README.md`).
8. Write the results in `docs/TEST_LOG.md`, fix what failed, then `/zen-handoff` and commit.

## Test data on the dev database (zen36_dev)

Tests never touch `zen36_dev`: each test class makes its own `zen36_test_<guid>` database and drops it. `zen36_dev` gets its
tables the first time the API runs in Development (or with the command below).

**Demo users and demo data** (Development only; whatever is already there is left alone, so run it as often as you like). From `backends/dotnet`:

```powershell
$env:ASPNETCORE_ENVIRONMENT = "Development"; dotnet run --project src/Zen36.Host --no-launch-profile -- seed-demo
```

It applies the migrations, then adds one role and one user per level, then the demo data below. All of them use password **123456** (set `Seed:DemoPassword`
to change it), with no forced change and no expiry. It refuses to run outside Development, because these users skip the password rules.

| User | Role | Can do |
|---|---|---|
| admin | ADMIN | everything |
| accountant | ACCOUNTANT | all finance and fixed assets except approvals, period close, reversals; tax set-up, returns (not filing them), certificates and eTIMS; project billing; scheduled reports |
| approver | APPROVER | every approval and every view, period close, reversals, tax filing, timesheet approval, lab verification; creates nothing |
| hrofficer | HR_OFFICER | HR and payroll except payroll approval |
| manager | PROJECT_MANAGER | projects: plan, team, costs, own time; approves time on their own projects; no billing |
| member | TEAM_MEMBER | own time on the projects they are on the team of |
| salesmanager | SALES_MANAGER | CRM with everyone's opportunities; sales quotations, orders, deliveries and invoices except approvals |
| sales | SALESPERSON | CRM with their own opportunities; sees sales orders |
| legal | LEGAL_OFFICER | contracts, cases, obligations and lawyers' fees except approvals; documents |
| banking | BANK_OPERATIONS | core banking access, daily GL totals and mapping except approvals |
| buyer | BUYER | purchase orders, goods receipts, returns and supplier invoices except approvals; no ledger, no stock |
| store | STOREKEEPER | inventory (no approvals), goods receipts, deliveries |
| cashier | CASHIER | POS: open/close shift, sell |
| school | SCHOOL_ADMIN | everything in the school, no ledger |
| teacher | TEACHER | students view, marks, attendance, results |
| doctor | DOCTOR | patients, appointments, triage, clinical notes |
| reception | HOSPITAL_FRONT_DESK | patients, appointments, billing |
| nurse | NURSE | patients, vital signs, wards |
| labtech | LAB_TECHNICIAN | laboratory and imaging results; `approver` confirms them |
| pharmacist | PHARMACIST | dispensing |
| viewer | VIEWER | every business view; no users or security |

Maker-checker: let one user create and another approve, e.g. `accountant` creates an invoice and `approver` approves it.
A teacher only enters marks for subjects where the teacher record has `userName = teacher`.

**Check it** from PowerShell:

```powershell
& "C:\Program Files\PostgreSQL\19\bin\psql.exe" -h localhost -U postgres -d zen36_dev -c "\dn"
```

```powershell
& "C:\Program Files\PostgreSQL\19\bin\psql.exe" -h localhost -U postgres -d zen36_dev -c "select user_name, display_name from iam.users order by 1"
```

**Demo data** goes in through the real API as the demo users (accountant creates, approver approves), so every rule and journal
applies. It is skipped when account 1010 already exists. Account codes match `appsettings.Development.json`.

| Area | What you get |
|---|---|
| Finance | KES; monthly periods 2026-2027; 36 accounts; VAT 16% (V16); bank KCB → 1010; opening capital 2,000,000; customers C001-C003; suppliers S001-S003; AR invoice LPO-101 approved, LPO-202 waiting for `approver` |
| Fixed assets | categories COMPUTERS (3 years) and VEHICLES (25% a year); a delivery van in use, a laptop waiting for `approver` |
| Stock and shop | warehouses MAIN, SHOP, PHARM; items SODA, BREAD, PAPER, AMOX with opening stock; payment methods CASH, MPESA; till T1 (SHOP) for `cashier` |
| HR and CRM | employees E001-E005; pay items for house allowance, pension, income tax and a loan (example rates, not legal advice); payroll for November 2026, approved; leads Jane Wambui, Paul Odhiambo |
| Customers (CRM) | accounts Lakeside Hotel (C001) and Baraka Clinics with contacts; leads Joyce Muthoni (qualified) and Hassan Ali; opportunities of `sales` (2) and `salesmanager` (1); activities; a ticket |
| Legal and documents | contracts Riverside Plaza lease, internet and phones, security guards (waiting); case Unpaid delivery claim with a lawyer's invoice from S004; two obligations; folders. The office `zen36_dev` has the lease (with a file), the case and the obligations, entered by hand |
| Banking | roles for the jobs of E001-E003, ledger accounts for core accounts 10001, 10050 and 40001; core banking users for E001 and E003; totals of 21 Dec 2026 (posted) and 22 Dec 2026 (account 20100 missing) |
| Projects | WEB (hours and costs, C001): approved time, one entry waiting, hosting cost, 77,250.00 to bill; FITOUT (fixed price 900,000.00, C002): deposit milestone reached |
| School | term 2026-T3, grade G7, streams 7E/7W, subjects MAT/ENG/SCI, students A001-A006; `teacher` is class teacher of 7E and teaches MAT in both; opener exam with marks (not published), fees with boarding and transport (not billed), a bursary, one boarder, a published timetable |
| Hospital | payers CASH, INS1 (10% co-pay) and SHA (pre-authorisation), services CONS/FBC/AMOX/BED/XRAY/DRESS, ward GEN (6 beds), patients P001 (insured) and P002, each with an open visit; a blood count waits in the laboratory |

To start again from nothing: drop and recreate `zen36_dev`, then run `seed-demo` again.

## Sending e-mail

In Development nothing is sent: each message is written as an `.eml` file to `src/Zen36.Host/App_Data/mail` (opens in Outlook or Thunderbird). For a real mail server, in the git-ignored `appsettings.Development.local.json` (or the environment, `Mail__Password`):

```json
"Mail": { "PickupFolder": "", "Host": "smtp.example.com", "Port": 587, "User": "erp@example.com", "Password": "...", "From": "erp@example.com" }
```

Port 587 with STARTTLS; port 465 does not work. Restart the API afterwards. Without `Host` or `From` the screens say that mail is not set up.

## Upgrading versions (keep it a one-file change)

Everything that names a version lives in **one place**, so an upgrade is a few lines plus a build:

| What | Where | How |
|---|---|---|
| .NET SDK | `backends/dotnet/global.json` | Install the new SDK on every PC, change `version` |
| .NET target | `backends/dotnet/Directory.Build.props` | `net11.0` → `net12.0` (no csproj names a framework) |
| NuGet packages | `backends/dotnet/Directory.Packages.props` | Central versions; no csproj has a version |
| EF tool (generates SQL migrations) | `backends/dotnet/dotnet-tools.json` | `dotnet tool update dotnet-ef --version <x>` |
| Java + Spring | `backends/java/pom.xml` | `<java.version>`, Spring Boot parent version, `spring-modulith.version` |
| Node packages | `frontend/package.json` | Bump, `npm install`, commit `package-lock.json` |
| PostgreSQL | `infra/docker-compose.yml` | Image tag (major upgrades need dump/restore) |

Steps for .NET: install SDK → change the four files → `.\tools\zen.ps1 build` → `.\tools\zen.ps1 test` →
(it also checks model vs SQL migrations: must say "in sync") → log in TEST_LOG.
What keeps it easy: warnings as errors (breaking changes show at once), architecture + unit tests, no
version numbers scattered in project files, and staying close to latest so each jump is small.

## What comes next

`docs/ROAD_TO_80.md` has the order, `.claude/notes/STATE.md` every open gap.
