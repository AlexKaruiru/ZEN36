-- Runs once when the dev database is created (docker-compose mounts it into docker-entrypoint-initdb.d).
-- On a server, run it by hand as a superuser: psql -U postgres -d zen36 -f db/postgres/000_bootstrap.sql
-- Tables are NOT created here: each module's EF Core migrations create its own schema and tables.

-- One schema per module (the migrations also create their own; listing them here documents the map).
CREATE SCHEMA IF NOT EXISTS ledger;     -- fin: chart of accounts, journals
CREATE SCHEMA IF NOT EXISTS reporting;  -- read-only views for reports and dashboards (plan.md §11)

-- Read-only role for report engines (Superset, Metabase, Power BI...). It sees only the reporting schema.
DO $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'zen36_reporting') THEN
        CREATE ROLE zen36_reporting NOLOGIN;
    END IF;
END $$;

GRANT USAGE ON SCHEMA reporting TO zen36_reporting;
ALTER DEFAULT PRIVILEGES IN SCHEMA reporting GRANT SELECT ON TABLES TO zen36_reporting;
