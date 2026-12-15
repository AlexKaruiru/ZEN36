---
paths:
  - "db/**"
  - "**/EfModelHistory/**"
  - "**/*.sql"
  - "**/Migrations/**"
---

# Database rules (detail: plan.md §5)

- **The schema is `db/postgres/migrations/<schema>/NNN_*.sql`** (plain SQL, run by both backends; contract in
  `migrations/README.md`). Never use EF `Database.Migrate()` or Flyway-only features.
- **Model change → `.\tools\zen.ps1 migration <Module> <WhatChanged>`** writes the next SQL file from the EF model.
  Review it (renames = drop + add; NOT NULL on existing rows needs a default/backfill). `zen.ps1 test` fails on drift.
- **Never edit or delete an applied migration** (checksums stop the app). Fix forward with a new file.
- Hand-written SQL (triggers, checks, functions, data fixes) is just another numbered file, e.g. `002_guards.sql`.
- **PostgreSQL first.** The ledger is always relational; NoSQL only for non-ledger data (documents, logs).
- **One schema per module.** A migration touches only its own module's schema.
- **Money:** `numeric(19,4)`. Dates with time: `timestamptz`. Ids: `uuid` or `bigint identity`, decided per table.
- **Names:** `snake_case` for tables and columns (Postgres folds unquoted names to lower case). Never quote
  identifiers to keep PascalCase.
- **Journals:** the posting engine enforces debits = credits in code; add a DB check (constraint or deferred
  trigger) as a second guard. Posted journals are never updated or deleted, only reversed.
- **Stored procedures/functions are optional adapters** for customers who want them. The posting engine logic
  stays in app code; a proc may not be the only place a business rule lives.
- **Reporting reads from the `reporting` schema** (views/materialised views), never straight from module tables.
- Every migration must run forward on an empty database and on a copy of the last one (integration tests do the
  first; `SchemaTests` also checks the SQL matches the EF model). Seed data lives in scripts, not in migrations,
  unless it is reference data the code needs (e.g. currency codes).
- Coming from T-SQL: ask the `pg-reviewer` agent to check functions, `ON CONFLICT`, sequences and locking.
