# ZEN36 Plan

A modern ERP with one Next.js frontend and a choice of backends, picked per customer.

---

## 0. Decisions made

| Decision | Choice | Date |
|---|---|---|
| First core backend | **.NET (ASP.NET Core)**: the team is strongest there. Java is kept as an empty shell for later | 2026-12-15 |
| First database | **PostgreSQL**: modern, open source, and PL/pgSQL is close to Oracle PL/SQL for in-database logic | 2026-12-15 |

---

## 1. Goal

- Build one **modern Next.js frontend** for an ERP.
- Run it against **different backend stacks**, picked by what each customer needs. The business logic stays the same across stacks.
- Support **different database styles**: logic in stored procedures, logic in app code, MSSQL, MySQL/PostgreSQL, and possibly NoSQL.
- Before building, study the leading open-source ERPs and a small banking system, so the accounting core (debits, credits, double entry) is right from the start.

---

## 2. References (`references/`)

Clone well-known repos into `references/`, then remove their git tracking so they are plain read-only source.

### Layout

```
references/
  SOURCES.md          <- repo URL, commit hash, licence, date cloned (fill in BEFORE deleting .git)
  erp-react/
  erp-java/
  erp-dotnet/
  banking/
```

### Candidate repos (check each one before cloning: still active, licence)

| Folder | Candidates | Why |
|---|---|---|
| erp-react | IDURAR ERP/CRM (React + Node), refine (React admin framework, has ERP-style examples), react-admin | Screen patterns, data grids, forms, admin layouts |
| erp-java | Apache OFBiz, iDempiere, Axelor Open Suite, metasfresh | Mature ERP domain models: GL, AR/AP, inventory, procurement |
| erp-dotnet | AccountGo (.NET Core accounting), MixERP (C#, logic heavy in PostgreSQL functions, archived), ABP framework samples | .NET layering. MixERP shows the "logic in the database" style |
| banking | Apache Fineract and a small ledger such as Formance Ledger or TigerBeetle (concepts only) | Learning only: double entry, chart of accounts, posting rules, reversals, period close. We are **not** building core banking |

### How to clone

```powershell
git clone --depth 1 <url> references/<folder>/<name>
```

Then write the URL, commit hash and licence into `SOURCES.md`, and delete that repo's `.git` folder.

### Licence rule

Most of these repos are **GPL / AGPL / EPL**. They are for **reading and learning only**. Never copy their code into ZEN36. Re-implement ideas in our own code.

---

## 3. Backend combinations

One core language per customer, plus optional small helper services.

| Option | Core (heavy, multi-threaded) | Optional helpers |
|---|---|---|
| A | Java (Spring Boot) | none |
| B | .NET (ASP.NET Core) | none |
| C | Java **or** .NET | small Node/TypeScript service |
| D | Java **or** .NET | Node + a little Python |

**Hard rule:** a customer never gets Java and .NET together. They choose one.

### What each language does

- **Core (Java / .NET):** all accounting and business logic: posting engine, GL, AR/AP, inventory, approvals, period close, batch jobs. This is the source of truth.
- **Node/TypeScript (optional):** lightweight edge work only: realtime/websockets, notifications, webhooks, file uploads, integrations with third-party APIs.
- **Python (optional):** reporting/analytics, data imports and cleansing, forecasting/ML. It reads data or calls the core API. It **never posts to the ledger directly**.

Helpers must never hold business rules the core doesn't know about. Otherwise the same logic has to be written twice.

---

## 4. How the frontend stays independent of the backend

**API-first, with one contract.**

```
contracts/openapi/      <- single OpenAPI spec = source of truth for every endpoint
contracts/tests/        <- one shared API test suite, run against EVERY backend
```

- The Next.js app calls **only** its own BFF layer (Next.js route handlers / server actions). The BFF calls whichever backend is deployed.
- The frontend's TypeScript client is **generated** from the OpenAPI spec. Java and .NET server stubs/DTOs are generated from the same spec.
- The **shared contract test suite** shows that the Java and .NET backends behave the same way: same inputs, same outputs, same error codes, same ledger results.
- Errors, pagination, filtering, dates/money format and auth tokens are defined once in the contract.

So changing the backend means changing the BFF's target URL. The frontend code does not change.

---

## 5. Database flexibility: do we need a middleware?

### Short answer

**Yes, there should be an abstraction. But it should be a data-access layer inside each core backend, not a separate middleware server.**

A standalone "DB middleware" service would add a network hop, another thing to deploy and monitor, and probably another language. It would also become the place where business logic drifts into. The same flexibility can be had inside the backend using **ports and adapters (repository pattern)**.

### How it works

```
Domain / services  ->  Repository interfaces (ports)
                          |-- ORM adapter            (EF Core / JPA-Hibernate)  -> MSSQL, PostgreSQL, MySQL
                          |-- Stored-procedure adapter (per dialect)             -> for "logic in DB" customers
                          |-- Document adapter (limited)                         -> NoSQL, non-ledger data only
```

- Business code calls `IJournalRepository.post(entry)`. It does not know or care whether that runs an ORM insert or a stored procedure.
- The adapter is picked by **configuration per deployment**.

### The three customer styles

| Style | What we do |
|---|---|
| "Put logic in SQL procs so support is easier" | SP adapter for agreed modules. Procs live in `db/<dialect>/procedures/` and are versioned with migrations |
| "Basic DB, we don't care how it's supported" | ORM adapter, all logic in app code (**default**) |
| "Pure MySQL / PostgreSQL, not MSSQL" | ORM handles most dialect differences. Migrations per dialect |
| "NoSQL" | See warning below |

### Warnings, so we don't over-promise

1. **Each stored-procedure dialect multiplies the work.** Writing the posting logic once in app code and again as procs for MSSQL, MySQL and PostgreSQL means maintaining it 4 times. Recommendation: the **posting engine stays in app code**. The SP option is offered for **reports, batch jobs and support/maintenance scripts**, not for the core ledger, unless a customer pays for one specific dialect.
2. **NoSQL and double-entry accounting don't fit well.** The ledger needs ACID transactions across several rows (debit and credit must commit together), strict constraints and reliable joins for reporting. Recommendation: the **ledger and financial data are always relational**. NoSQL is acceptable for documents, attachments, audit/event logs, product catalogues and caching. If a customer insists on NoSQL only, treat it as a separate, priced project.
3. **Migrations** are kept per dialect (Flyway for Java, EF Core migrations or DbUp for .NET), all generated from one logical schema definition.

### PostgreSQL notes (coming from T-SQL)

- **Procedures vs functions:** PostgreSQL has had `CREATE PROCEDURE` (run with `CALL`) since v11, and procedures can `COMMIT`. To **return rows** like a T-SQL proc does, use a function with `RETURNS TABLE (...)` / `RETURNS SETOF`, or a refcursor.
- **Language:** PL/pgSQL. It is close to Oracle PL/SQL (`DECLARE ... BEGIN ... EXCEPTION ... END`), with `$$` quoting around the body.
- **Naming:** unquoted names are folded to lowercase, so use `snake_case` everywhere and never quote identifiers.
- **Syntax differences:** `LIMIT/OFFSET` instead of `TOP`; `||` joins strings; `ILIKE` for case-insensitive matching; `GENERATED ... AS IDENTITY` instead of `IDENTITY(1,1)`; `now()` instead of `GETDATE()`; `RETURNING` instead of `OUTPUT`.
- **Money:** use `numeric(19,4)`, never `money` or `float`.
- **Schemas:** use schemas to group modules (`core`, `hr`, `procurement`, `edu`, ...). This fits the module-per-schema licensing model.
- **Concurrency:** MVCC means readers don't block writers. Autovacuum must stay on. Use `SELECT ... FOR UPDATE` when locking ledger balances.
- **.NET tooling:** Npgsql + `Npgsql.EntityFrameworkCore.PostgreSQL`; migrations through EF Core (or DbUp for raw SQL scripts and procedures).

```
db/
  schema/               <- logical model (tables, keys, constraints) documented once
  mssql/  migrations/  procedures/
  postgres/ migrations/ procedures/
  mysql/  migrations/  procedures/
```

---

## 6. Industries and module licensing (schools, hospitals, banks)

### Short answer

**Yes. This is a standard ERP pattern** (Odoo apps, Dynamics licences and SAP industry solutions all work this way). Build one **shared core**, add **industry packs** on top, and switch modules on or off for each customer through a **licence/entitlement config**. Every customer gets the same codebase. Only the config changes.

### Shared core vs industry packs

| Layer | Modules | Who gets it |
|---|---|---|
| **Core** (always on) | Organisation/branches, users and roles, chart of accounts, GL, journals and posting, periods and close, audit log, reporting | Everyone |
| **Common business** (licensable) | AR, AP, cash and bank, procurement, inventory, fixed assets, HR, payroll, budgeting, documents/approvals | Most customers |
| **Education pack** | Students, admissions, classes/timetable, fee structures and fee billing (posts to AR/GL), exams/grades, parent portal | Schools |
| **Healthcare pack** | Patients, appointments, billing and insurance claims (posts to AR/GL), pharmacy stock (uses inventory), wards/beds | Hospitals |
| **Banking back-office** | No separate pack: banks use the core + common modules (procurement, HR/staff, payroll, fixed assets, budgeting) with a bank setup template. See the note below | Banks / SACCOs / MFIs |

Industry modules **never write to the ledger by themselves**. They raise business events (a fee invoice, a patient bill, a payroll run, a purchase invoice), and the core posting engine turns those into debits and credits using **configurable posting rules**. That keeps one accounting engine for all industries.

### Note on banking

**For banks, ZEN36 is a back-office ERP only: procurement, staff management and salaries** (plus the GL, fixed assets and budgeting that come with them).

**Core banking is out of scope**: customer accounts, deposits, loans, interest, tellers and channels. The bank keeps its own core banking system. At most, ZEN36 might later export or import GL summaries to or from it, through a defined interface. ZEN36 never runs those operations itself.

What a bank customer does need from us:
- Stronger **approval workflows and segregation of duties** for procurement and payroll (maker-checker).
- A **full audit trail**, because regulators and auditors will ask for it.
- Bank-style roles and wording in the `bank` setup template.

The `references/banking/` repos are only for learning double-entry concepts (posting, reversals, period close). They are not a feature we will build.

Healthcare also carries **patient-data privacy** rules (encryption, access logging, data residency). Keep those in mind when designing that pack.

### How locking and unlocking works

1. **Module registry.** Every module has an ID, a version, the modules it depends on (e.g. `edu.fees` needs `core.ar`), its permissions, its menu entries and its API routes.
2. **Entitlements per customer.** A signed licence file or DB record says which modules are on, plus limits (users, branches, expiry). It is signed so a customer can't edit it themselves.
3. **Backend enforcement (the real lock).** APIs of a disabled module are not registered, or they return `403 module_not_licensed`. Background jobs for disabled modules don't run. The frontend alone is **never** trusted to lock anything.
4. **Frontend enforcement (the visual lock).** The BFF fetches `/me/entitlements` at login. Menus, pages and widgets of disabled modules are hidden, and routes are guarded.
5. **Database.** Each module owns its migrations. A module's tables are created when it is first enabled, so a school's database has no hospital tables.
6. **Industry templates.** On setup, choose `school`, `hospital` or `bank`. This preloads the right modules, chart of accounts template, posting rules, roles and **wording** (e.g. "Student" or "Patient" in place of "Customer").

### Rules to keep it manageable

- Industry packs depend on the core. The core **never** depends on a pack.
- Packs don't call each other directly. If two need to share something, it moves down into the common layer.
- Each module has its own **contract section** in the OpenAPI spec and its own tests, so the Java and .NET backends must both implement every licensable module the same way.
- Customer-specific requests go into **config** (fields, workflows, posting rules, report layouts). Never `if customer == X` in code.

---

## 7. Backend architecture (.NET first, same shape in Java)

### Is "model, dto, interfaces, repository, services, controllers, shared" a good structure?

**The layers are right. Two adjustments make it modern and suited to this project:**

1. **Group by module first, then by layer inside each module.** A single global `Models/`, `Services/` and `Controllers/` folder for the whole app turns into a junk drawer of hundreds of files. It also fights module licensing (section 6), because you can't cleanly lock "Payroll" when its pieces are spread across every folder. This approach is called a **modular monolith** with **clean architecture** inside each module.
2. **Keep "shared" small and strict.** A `Utils` folder becomes a dumping ground. Name it **SharedKernel**: it holds only technical building blocks with no business meaning. If something has business meaning, it belongs in a module.

Interfaces also move: **repository interfaces belong next to the services that use them**, and the implementations sit in infrastructure. This is what makes the database adapters in section 5 swappable (EF Core vs stored procedures).

### Layers inside each module (your list, placed correctly)

| Layer | Contains (your names) | Depends on |
|---|---|---|
| **Domain** | **Models**: entities, value objects (Money, AccountCode), enums, domain events, business rules on the entity itself | Nothing (no EF, no ASP.NET) |
| **Application** | **DTOs** (request/response), **Interfaces** (`IJournalRepository`, `IClock`, ...), **Services** (use cases: `PostJournal`, `RunPayroll`), validators, mapping | Domain, SharedKernel |
| **Infrastructure** | **Repositories** (EF Core adapter, stored-procedure adapter), EF configurations, module migrations, external API clients | Application, Domain |
| **Api** | **Controllers** (thin): HTTP ↔ DTO ↔ service call. No business logic | Application |

Dependencies point **inwards only**: Api → Application → Domain, and Infrastructure → Application.

### Folder layout

```
backends/dotnet/
  Zen36.sln
  src/
    Zen36.Host/                     <- Program.cs, DI wiring, auth, middleware, ProblemDetails, module + licence loading
    Zen36.SharedKernel/             <- base Entity, Result/Error, Money, paging, guard clauses, IClock, domain-event base
    Zen36.Infrastructure.Common/    <- base DbContext setup, Npgsql config, outbox, logging, caching, file storage
    Modules/
      Zen36.Modules.Ledger/         <- core: chart of accounts, journals, posting engine, periods
        Domain/        (Models)
        Application/   (Dtos/, Interfaces/, Services/, Validators/)
        Infrastructure/(Repositories/Ef/, Repositories/StoredProc/, Configurations/, Migrations/)
        Api/           (Controllers/)
        LedgerModule.cs   <- registers this module's services/routes if licensed
        Contracts/        <- the ONLY public surface other modules may use (interfaces + integration events)
      Zen36.Modules.Hr/
      Zen36.Modules.Payroll/
      Zen36.Modules.Procurement/
      Zen36.Modules.Education/       (later)
      Zen36.Modules.Healthcare/      (later)
  tests/
    Zen36.UnitTests/
    Zen36.IntegrationTests/         <- real PostgreSQL via Testcontainers
    Zen36.ArchitectureTests/        <- enforce the dependency rules below
```

Start with **one project per module** (folders for the layers). Split a module into separate projects per layer only if it grows big.

### Rules

- **Controllers are thin.** They validate input, call one service, and return a DTO. They never touch a repository or DbContext.
- **Never return entities from the API.** Always map to DTOs, because the DTOs *are* the OpenAPI contract.
- **Modules don't reach into each other.** Payroll may not use Ledger's repositories or tables. It calls Ledger through `Ledger.Contracts` (e.g. `IPostingService`) or publishes an event. **Each module owns its own PostgreSQL schema.**
- **Only the Ledger posting engine writes journal entries.** Other modules ask it to post.
- **Errors:** services return `Result`/`Error`. The Host turns these into standard **ProblemDetails** responses, so the Java backend can return exactly the same thing.
- **Money** is a value object backed by `decimal` / `numeric(19,4)`. Never `double`.
- **Architecture tests** (NetArchTest or ArchUnitNET) fail the build if a rule is broken, e.g. Domain referencing EF Core or one module referencing another module's internals.

### Suggested .NET libraries

| Need | Choice |
|---|---|
| ORM | EF Core + `Npgsql.EntityFrameworkCore.PostgreSQL` |
| Raw SQL / procedures | Dapper (inside the StoredProc repositories) |
| Validation | FluentValidation |
| Mapping | Hand-written mapping or Mapperly (source generated). Avoid AutoMapper, which moved to a commercial licence |
| Use-case dispatch | Plain service classes. Skip MediatR (also commercial now, and not needed) |
| Logging / tracing | Serilog + OpenTelemetry |
| API docs | OpenAPI, checked against `contracts/openapi` |
| Tests | xUnit, Testcontainers (PostgreSQL), NetArchTest |

### Same shape in Java (for the shell)

| .NET | Java (Spring Boot) |
|---|---|
| Module project | Maven/Gradle module (or Spring Modulith module) |
| Domain models | Plain Java classes/records (no JPA annotations in domain if possible) |
| DTOs | Java `record`s |
| Interfaces (ports) | Java interfaces in `application` package |
| Repositories | Spring Data JPA / JdbcTemplate adapters in `infrastructure` |
| Services | `@Service` classes |
| Controllers | `@RestController` |
| SharedKernel | `shared-kernel` module |
| Architecture tests | ArchUnit |

---

## 8. Proposed repo layout

```
ZEN36/
  plan.md
  references/           <- cloned, de-gitted reference repos (read only)
  contracts/            <- OpenAPI spec + shared API test suite
  frontend/             <- Next.js app (+ BFF)
  backends/
    dotnet/             <- ASP.NET Core core (built first)
    java/               <- Spring Boot shell only: skeleton + generated contract stubs, filled in later
    node/               <- optional helper service
    python/             <- optional reporting/import service
  db/                   <- per-dialect migrations and optional procedures
  modules/              <- module registry: one manifest per module (id, deps, permissions, menus)
  docs/                 <- domain notes (chart of accounts, posting rules, modules)
```

---

## 9. Phases

1. **References:** clone, fill in `SOURCES.md`, remove `.git`. Study and write `docs/` notes on GL, posting rules, chart of accounts and the module list.
2. **Domain and contract:** define the accounting core (accounts, journals, periods, posting, reversal) and the first modules in the OpenAPI spec.
3. **Frontend shell:** Next.js app, auth, layout, navigation, generated API client, BFF.
4. **First backend:** build the .NET core with EF Core + Npgsql on PostgreSQL. Make the contract tests pass. Keep the Java shell compiling against the generated contract stubs.
5. **Java backend (later):** fill in the Java shell against the same contract and the same tests, when a customer needs it.
6. **DB adapters:** add the other dialects, then the SP adapter for the agreed modules.
7. **Module licensing:** module registry, signed entitlements, backend and frontend enforcement, industry setup templates.
8. **Industry packs:** first pack for the first real customer (school, hospital, or the bank back-office template).
9. **Helpers:** Node and Python services, only when a customer needs them.

---

## 10. Open decisions

- [ ] Which ERP modules are in scope first (GL, AR, AP, inventory, procurement, payroll, ...)?
- [x] Default database for development: **PostgreSQL** (see section 0).
- [x] Which core first: **.NET** (see section 0).
- [ ] Auth approach (own identity service vs Keycloak / Entra / other)?
- [ ] Multi-tenant (one install, many companies) or one install per customer?
- [ ] Final list of reference repos after checking licences.
- [ ] Which industry pack first: school, hospital or bank back-office?
- [ ] For banks: do we need a GL interface to their core banking system, or is ZEN36 fully standalone?
- [ ] Licence format (signed file vs licence server) and who issues it.
