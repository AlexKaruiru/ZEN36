# db/postgres

PostgreSQL 18. The database schema is **plain SQL** that both backends run the same way.

| Path | What | When it runs |
|---|---|---|
| `migrations/<schema>/NNN_*.sql` | **The schema**, versioned, per module (rules + runner contract: `migrations/README.md`) | Automatically: API startup in Development, or `migrate` in deployments |
| `000_bootstrap.sql` | Schema map, read-only `zen36_reporting` role | Once per database (docker runs it automatically) |
| `reporting/*.sql` | Views in the `reporting` schema for report engines | After migrations |
| `procedures/*.sql` | Optional SQL adapters for customers who want procedures | Only if the customer wants them |

## How a model change reaches the database (almost automatic)

1. Change the C# entity (e.g. add `Phone` to `Account`) and its EF configuration.
2. `.\tools\zen.ps1 migration Ledger AddAccountPhone` → EF compares the model with its last snapshot and writes
   `migrations/ledger/NNN_add_account_phone.sql`. Nothing is applied yet.
3. Read the file (30 seconds): renames come out as drop + add, and a new NOT NULL column on a table with rows needs a
   default or a backfill. Add any data fix to the same file.
4. `.\tools\zen.ps1 test`: fails if any model change has no SQL file (so drift can't be committed).
5. Commit. Every environment applies it by itself: `zen.ps1 run` (Development) or `Zen36.Host migrate` in a
   deployment. The runner records each file with a checksum in `<schema>.schema_migrations`.

EF's snapshots (`Infrastructure/EfModelHistory` in each .NET module) are only the diff engine for step 2: they are
never run against a database and never shipped to Java customers. The database shows no trace of .NET.

## Run (on a PC with PostgreSQL or Docker)

```
docker compose -f infra/docker-compose.yml --env-file infra/.env up -d     # or a local PostgreSQL 18
.\tools\zen.ps1 migrate                                                  # or: .\tools\zen.ps1 run
psql "postgresql://zen36:zen36_dev@localhost:5432/zen36" -f db/postgres/reporting/v_trial_balance.sql
```

Without the app (DBA): run the files of each schema in number order with `psql -1 -f`, and insert a row in
`<schema>.schema_migrations` for each (see the contract), or the app will try to apply them again.
