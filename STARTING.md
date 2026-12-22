# Starting ZEN36

Read this first on any PC. Design: `plan.md`. Rules for Claude: `CLAUDE.md`. Where we stopped:
`.claude/notes/STATE.md`. Test results per PC: `docs/TEST_LOG.md`.

## What ZEN36 is (short)
A modular ERP for schools, hospitals and banks (banks: back office only, never core banking).
One **Next.js** frontend with a BFF, over **interchangeable backends** that share one OpenAPI contract.
**.NET 11 first**, Java (Spring Boot 4) as a shell for later. **PostgreSQL 18** first. Modules are switched
on per customer by licence; the backend enforces it.

## Where things are

| Folder | What | State |
|---|---|---|
| `plan.md` | The design (sections 0–14) | done |
| `references/` | Cloned reference repos, git removed, read only. List + licences: `references/SOURCES.md` | done |
| `contracts/openapi.yaml` | The API contract: system + Ledger endpoints | v0.1 |
| `backends/dotnet/` | ASP.NET Core 11 modular monolith: Host, SharedKernel (base classes + audit), Infrastructure.Common, **Ledger module**, tests | **builds, 22 tests pass** |
| `backends/java/` | Spring Boot 4.2 + Spring Modulith shell (layout + contract + modularity test) | written, not built |
| `frontend/` | Next.js 16 + React 19 + Tailwind 4 + BFF proxy; home, chart of accounts, post-a-journal pages | written, not installed |
| `db/postgres/` | **Schema as plain SQL migrations** (`migrations/ledger/001_initial.sql`, `002_guards.sql`), bootstrap, trial-balance view, optional function | written, not run on PostgreSQL |
| `infra/docker-compose.yml` | PostgreSQL 18 for local dev | written, not run |
| `modules/` | Module manifests (`core`, `fin`) | started |
| `tools/zen.ps1` | One script for check / build / test / migration / migrate / run / front | works |
| `.claude/` | Claude rules, mini agents, skills, notes (shared across PCs) | done |

## The first slice (what is actually built)

**Ledger (`fin`)**, end to end:
- Chart of accounts: list, create (unique code).
- Post a journal: at least 2 lines, each line one-sided, debits = credits, max 4 decimals, active accounts only.
  Gap-free journal numbers (locked counter row).
- Reverse a journal: posts the mirror image, marks the original Reversed. Posted journals are never edited.
- `IPostingService` in `Ledger.Contracts`: how every other module (payroll, procurement…) will post.
- Database guards (`db/postgres/migrations/ledger/002_guards.sql`): journal must balance at COMMIT, posted lines can't be updated or deleted,
  a journal header can only go Posted → Reversed.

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
| `pnpm install` / run the frontend | no (npm blocked) | needs Node 22+ and npm access |
| Build Java | no (no JDK) | JDK 25 + Maven |

Run `.\tools\zen.ps1 check` on any PC to see what it can do. Record every run on another PC in
`docs/TEST_LOG.md`.

## Runbook for a full dev PC (do in order, tick in TEST_LOG)

0. **New PC, before the first clone:** `git config --global core.longpaths true` (some `references/` paths pass
   Windows' 260-character limit; without it the clone or `git add` fails with "Filename too long").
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
6. **Frontend:** `cd frontend`, `copy .env.example .env.local`, `corepack enable`, `pnpm install` (commit
   `pnpm-lock.yaml`), `pnpm dev` → http://localhost:3000. Check: menu shows Finance; accounts list; post a journal;
   an unbalanced journal shows the backend's error. Then `pnpm typecheck`, `pnpm lint`, `pnpm build`
   (or `.\tools\zen.ps1 front`).
7. **Java (optional):** `cd backends/java`, `mvn verify` (modularity test only).
8. Write the results in `docs/TEST_LOG.md`, fix what failed, then `/zen-handoff` and commit.

## Upgrading versions (keep it a one-file change)

Everything that names a version lives in **one place**, so an upgrade is a few lines plus a build:

| What | Where | How |
|---|---|---|
| .NET SDK | `backends/dotnet/global.json` | Install the new SDK on every PC, change `version` |
| .NET target | `backends/dotnet/Directory.Build.props` | `net11.0` → `net12.0` (no csproj names a framework) |
| NuGet packages | `backends/dotnet/Directory.Packages.props` | Central versions; no csproj has a version |
| EF tool (generates SQL migrations) | `backends/dotnet/dotnet-tools.json` | `dotnet tool update dotnet-ef --version <x>` |
| Java + Spring | `backends/java/pom.xml` | `<java.version>`, Spring Boot parent version, `spring-modulith.version` |
| Node packages | `frontend/package.json` | Bump, `pnpm install`, commit `pnpm-lock.yaml` |
| PostgreSQL | `infra/docker-compose.yml` | Image tag (major upgrades need dump/restore) |

Steps for .NET: install SDK → change the four files → `.\tools\zen.ps1 build` → `.\tools\zen.ps1 test` →
(it also checks model vs SQL migrations: must say "in sync") → log in TEST_LOG.
What keeps it easy: warnings as errors (breaking changes show at once), architecture + unit tests, no
version numbers scattered in project files, and staying close to latest so each jump is small.

## Next steps after the runbook passes
- Decide the open items in plan.md §14 (UI kit, authentication provider, hosting).
- Authentication → replaces the dev user (`Auth:DevUserName`) in `HttpCurrentUser`.
- Signed licence entitlements instead of `Licensing:EnabledModules`.
- Accounting periods (open/close) and the trial-balance endpoint in the contract.
- Second module: HR & payroll posting through `IPostingService` (`/zen-new-module Hr hr`).
- Shared contract test suite that runs against .NET and later Java.
