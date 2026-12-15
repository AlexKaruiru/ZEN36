# db/postgres/migrations — the one source of truth for the database

Plain, versioned SQL. **Both backends run exactly these files** (.NET now, Java later), so a database never
shows which backend built it, and a customer can switch backend without touching the schema.

## Layout
```
migrations/
  <schema>/                 one folder per module schema (ledger, hr, proc, ...)
    001_initial.sql
    002_guards.sql
    NNN_short_description.sql
```

## Rules
1. **Forward only.** Never edit or delete a file once it has run anywhere outside your own PC: the runner stores
   a checksum and refuses to start if an applied file changed. Fix mistakes with a new file.
2. **Numbers are 3 digits, no gaps, one folder per schema.** `NNN_` + lowercase words joined by `_`.
3. **A file touches only its own schema** (plus `reporting` views, which belong in `db/postgres/reporting`).
4. Each file runs in **one transaction**. Don't put `BEGIN`/`COMMIT` in it. Statements that can't run in a
   transaction (`CREATE INDEX CONCURRENTLY`, `ALTER TYPE ... ADD VALUE` on old servers) need their own file and a
   note to the runner (not supported yet: ask first).
5. Names `snake_case`, money `numeric(19,4)`, date-times `timestamptz`, constraints named
   `pk_<table>`, `fk_<table>_<ref>_<column>`, `ix_<table>_<columns>`, `ck_<table>_<rule>`.
6. The EF Core model (.NET) and JPA entities (Java) must match these tables. The integration test
   `SchemaMatchesModel` fails if a table or column is missing or has the wrong nullability or length.
   `.\tools\zen.ps1 model-sql <Module>` prints what EF expects, to help write the SQL.

## Runner contract (both backends implement exactly this)
For each licensed module, in order:
1. Take a session advisory lock: `SELECT pg_advisory_lock(hashtext('zen36.migrations'))` (unlock at the end),
   so two app instances never migrate at once.
2. `CREATE SCHEMA IF NOT EXISTS <schema>`.
3. Create the history table if missing:
   ```sql
   CREATE TABLE IF NOT EXISTS <schema>.schema_migrations (
       version     integer      PRIMARY KEY,         -- NNN from the file name
       name        text         NOT NULL,            -- file name without .sql
       checksum    char(64)     NOT NULL,            -- SHA-256 hex (lower case) of the file, line endings as \n, no BOM
       applied_by  text         NOT NULL,            -- current_user
       applied_at  timestamptz  NOT NULL DEFAULT now(),
       runner      text         NOT NULL             -- free text, e.g. 'zen36 1.0'
   );
   ```
4. For every applied version: if the file is missing or its checksum differs → **stop with an error**.
5. Apply each pending file in version order: one transaction per file = the file's SQL + the history insert.
6. Release the lock.

Run it: start the API with `Database:MigrateOnStartup=true` (Development does), or run only the migrations:
`dotnet Zen36.Host.dll migrate` (`.\tools\zen.ps1 migrate`). Java: the same contract, to be implemented.
