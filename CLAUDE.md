# ZEN36 — Rules for Claude

Committed on purpose: every PC that clones this repo gets the same rules. Keep this file short.
`plan.md` is the source of truth for the design; this file only holds what Claude must not get wrong.

- **Where we stopped (read first in a new session):** `.claude/notes/STATE.md`
- **Project map, what's built, runbook per PC:** `STARTING.md` · test results: `docs/TEST_LOG.md`
- **Commands:** always `.\tools\zen.ps1 <check|build|test|test-all|migration|sql|run|front>`, not hand-built ones.
- **How we work, token habits:** `.claude/notes/WORKFLOW.md`
- **Rules per folder** load on their own from `.claude/rules/` when Claude touches those files.
- **Mini agents** (`.claude/agents/`) and **skills** (`.claude/skills/`, type `/zen-…`) are listed in `.claude/README.md`.

## What ZEN36 is
A modular ERP: one **Next.js** frontend (with a BFF) over **interchangeable backends** that share one
OpenAPI contract: **.NET (ASP.NET Core)** and **Java (Spring Boot)** answer the same on all routes. A change is made in both.
**PostgreSQL** first. Customers are schools, hospitals and banks (banks get **back-office only**:
procurement, staff, payroll; **never core banking**). Modules are switched on per customer by licence.

## Golden rules
1. **The contract comes first.** Change `contracts/` (OpenAPI, event schemas) before backend or frontend code.
   DTOs are the contract. Never return entities from an API.
2. **Never .NET and Java for one customer.** Node and Python are optional helpers only, never the core.
3. **Modules talk only through `Contracts/` and events.** Each module owns its own PostgreSQL schema.
   No module reads another module's tables or repositories.
4. **The schema is plain SQL** in `db/postgres/migrations/` (shared by both backends). Model change →
   `.\tools\zen.ps1 migration <Module> <Change>`; never edit an applied migration.
5. **Only the Ledger posting engine writes journal entries.** Debits = credits on every journal, in code and in tests.
6. **Money is `decimal` / `numeric(19,4)`.** Never `double`/`float`.
7. **Licence checks are enforced in the backend.** The frontend hiding a menu is cosmetic, never the lock.
8. **Never copy code from other projects** into ZEN36 (many ERPs are GPL/AGPL). Learn the idea, write our own. What to aim for
   is in `docs/research/BENCHMARK.md`; the list of projects studied in 2026 is in `docs/research/REFERENCE_PROJECTS.md`.
9. **No AutoMapper, no MediatR** (commercial licences now). Use Mapperly or hand mapping; FluentValidation; Serilog.
10. **AI only drafts; a human approves.** Every AI action is audited.
11. **No secrets in git.** `.env`, keys and `appsettings.*.local.json` stay local; commit `.env.example` instead.
12. **The user commits and pushes.** Ask before any push, deploy, DB write on a shared server, or other outward action.
    Report results honestly: if a build or test failed, say so with the output.

## Working on several PCs
- Before stopping on one PC, run `/zen-handoff` so `STATE.md` says what is done, untested and next.
- Machine-only settings go in `.claude/settings.local.json` (gitignored), never in `settings.json`.
- A path or command named in a note may be stale on this PC: check it exists before relying on it.
- Not every PC can run everything (the office PC has no Docker and may not install npm packages). Run
  `.\tools\zen.ps1 check`; write what you could not run as NOT RUN in `docs/TEST_LOG.md`, never as passed.
