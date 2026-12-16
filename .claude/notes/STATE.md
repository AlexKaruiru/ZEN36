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
  SQL `005_add_posting_rules.sql`. **Next session:** write + run the tests listed in TEST_LOG open checks; dev needs a
  second user to approve (e.g. an `X-Dev-User` header in Development only).
- **Verified here:** `zen.ps1 build` 0 warnings; `zen.ps1 test` 26/26 (on .NET 11); migration generator dry run OK.
- **Untested:** SqlMigrator on real PostgreSQL, integration tests, running against PostgreSQL, the whole frontend, the Java shell. See `docs/TEST_LOG.md` open checks.
- **Next step:** on a full dev PC run the `STARTING.md` runbook and fill in `docs/TEST_LOG.md`.
- **Open questions:** plan.md §14 (UI kit, auth provider, hosting). Must every posting date sit in an Open period?

## History
- 2026-12-15: plan.md, references cloned + de-gitted, .gitignore, Claude setup (CLAUDE.md, .claude/).
