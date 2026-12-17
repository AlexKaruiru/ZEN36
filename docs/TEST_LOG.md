# Test log

One row per check, newest first. Name the PC (e.g. `office-laptop`, `home-desktop`) and what it can run
(`.\tools\zen.ps1 check`). Runbook steps are in `STARTING.md`. Keep failures: write the error and the fix.

## PCs

| PC | dotnet | NuGet | npm | Docker | PostgreSQL | Java | Notes |
|---|---|---|---|---|---|---|---|
| office (first PC) | 11 (+10) | yes | **blocked** | no | no | no | IT policy: no npm install, no PostgreSQL |

## Runs

| Date | PC | Area | Command / step | Result | Notes |
|---|---|---|---|---|---|
| 2026-12-16 | office | .NET | Ledger posting rules (maker-checker rules API, `POST /journals/by-rule`, `IPostingService.PostByRuleAsync`); migration `005_add_posting_rules.sql`; `zen.ps1 build` | PASS (build only) | Tests NOT RUN on purpose (token budget); no new tests written yet |
| 2026-12-18 | office | .NET | One API prefix: `ApiRoutes.Prefix` + `ApiPrefixConvention` (Infrastructure.Common); controllers now use relative routes (`ledger/...`, `system`); `zen.ps1 build` | PASS (build only) | Tests NOT RUN; URLs unchanged (`/api/v1/...`), integration tests will confirm |
| 2026-12-18 | office | .NET | `PostingRuleTests` (19 unit cases: create/validate, apply mapping, zero/unknown/missing/negative amounts, maker cannot approve, update re-pends); `zen.ps1 test` | PASS 57/57, model vs SQL in sync | Posting-rules integration tests still NOT WRITTEN/RUN (need Docker + dev second user) |
| 2026-12-18 | office | .NET | Development-only `X-Dev-User` header (`HttpCurrentUser`) for maker-checker; `PostingRuleApiTests` (3 integration tests: approve by other user then post-by-rule balanced, maker self-approve 422, PUT replaces lines + re-pends, unknown account 422, duplicate code 409); `zen.ps1 build` + `test` | PASS build, unit 57/57 | `PostingRuleApiTests` NOT RUN (no Docker) |
| 2026-12-16 | office | .NET/DB | Ledger fiscal periods (open/close/reopen API, posting refused in closed periods); migrations `003_add_fiscal_period.sql` (generated) + `004_fiscal_period_guards.sql`; `zen.ps1 build`, `zen.ps1 test` | PASS | 38/38 (+12 unit); model vs SQL in sync |
| 2026-12-16 | office | DB | `FiscalPeriodApiTests` (3 integration tests), migrations 003/004 on PostgreSQL | NOT RUN | needs Docker/PostgreSQL |
| 2026-12-15 | office | .NET/DB | Switched schema to plain SQL migrations (`db/postgres/migrations`) + `SqlMigrator`; `zen.ps1 build`, `zen.ps1 test` | PASS | 26/26; model vs SQL in sync. Dry run: added a field → `zen.ps1 test` flagged drift → `zen.ps1 migration` wrote `ALTER TABLE ledger.accounts ADD notes text;` → in sync; then reverted |
| 2026-12-15 | office | DB | `SqlMigrator` against real PostgreSQL, `SchemaTests` (3 tests) | NOT RUN | needs Docker/PostgreSQL |
| 2026-12-15 | office | .NET | Upgrade to .NET 11 (SDK 11.0.101, EF Core 11.0.1, Npgsql 11.0.0): `zen.ps1 build`, `zen.ps1 test` | PASS | 0 warnings, 22/22; `has-pending-model-changes`: none, InitialLedger still valid |
| 2026-12-15 | office | .NET | `.\tools\zen.ps1 build` | PASS | 0 warnings, 0 errors (warnings are errors) |
| 2026-12-15 | office | .NET | `.\tools\zen.ps1 test` | PASS | 22/22: Ledger domain, maker-checker, architecture rules |
| 2026-12-15 | office | .NET | `dotnet ef migrations add InitialLedger` | PASS | + `db/postgres/generated/ledger_migrations.sql` |
| 2026-12-15 | office | .NET | `.\tools\zen.ps1 test-all` (integration) | NOT RUN | needs Docker |
| 2026-12-15 | office | DB | runbook step 2, 5 | NOT RUN | no PostgreSQL |
| 2026-12-15 | office | Frontend | runbook step 6 | NOT RUN | npm blocked; only JSON validity + message keys checked |
| 2026-12-15 | office | Java | `mvn verify` | NOT RUN | no JDK |

## Open checks (move to Runs when done)
- [ ] Integration tests pass against real PostgreSQL (8 tests: Ledger API incl. DB guard, plus `SchemaTests`: SQL matches EF model, re-run is a no-op, edited migration refused).
- [ ] `.\tools\zen.ps1 migrate` on an empty database creates the ledger schema and 5 rows (001–005) in `ledger.schema_migrations`.
- [ ] **Posting rules: run `PostingRuleApiTests`** with `zen.ps1 test-all` on a Docker PC (written + compiled 2026-12-18). Watch the PUT test: EF must delete old lines before inserting (unique (rule, line_no)).
- [ ] `FiscalPeriodApiTests` pass (closed period → 422 `ledger.period_closed`; overlap → 409; DB trigger refuses a raw INSERT into a closed period).
- [ ] App migrates on startup; Scalar UI at /scalar; manual Ledger checks (runbook step 4).
- [ ] Trial balance view sums to 0; audit_log rows written (runbook step 5).
- [ ] Frontend installs, typechecks, lints, builds; pages work against the API (runbook step 6). Commit `pnpm-lock.yaml`.
- [ ] Java shell `mvn verify` (Spring Boot 4.2.0 + Spring Modulith 2.2.0 versions resolve).
