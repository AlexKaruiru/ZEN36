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
| **Core** (always on) | `core` platform + `fin` finance and accounting (see catalogue below) | Everyone |
| **Common business** (licensable) | CRM, Sales, Point of Sale, Procurement, Inventory, Fixed Assets, HR and statutory control (incl. payroll), Legal, EDMS, Reporting | Picked per customer |
| **Education pack** | Students, admissions, classes/timetable, fee structures and fee billing (posts to AR/GL), exams/grades, parent portal | Schools |
| **Healthcare pack** | Patients, appointments, billing and insurance claims (posts to AR/GL), pharmacy stock (uses inventory), wards/beds | Hospitals |
| **Banking back-office** | No separate pack: banks use the core + common modules (procurement, HR/staff, payroll, fixed assets, legal, EDMS) with a bank setup template. See the note below | Banks / SACCOs / MFIs |

Industry modules **never write to the ledger by themselves**. They raise business events (a fee invoice, a patient bill, a payroll run, a purchase invoice), and the core posting engine turns those into debits and credits using **configurable posting rules**. That keeps one accounting engine for all industries.

### Common module catalogue

These are the licensable building blocks every industry draws from. Each one is its own module (own schema, own Contracts, own reports), as described in section 7.

| Module ID | Module | Main scope | Posts to ledger via engine? |
|---|---|---|---|
| `core` | Platform core (always on) | Organisation, branches, users, roles, permissions, licensing, settings, audit log, workflow/approvals, notifications | – |
| `fin` | Finance and accounting (always on) | Chart of accounts, GL, journals, posting engine, periods/close, AR, AP, cash and bank, budgeting, tax setup, multi-currency | Owns it |
| `crm` | CRM | Leads, contacts, accounts, opportunities, activities, campaigns, customer service tickets | No |
| `sales` | Sales | Quotes, sales orders, pricing/discounts, delivery, sales invoices, returns | Yes (invoices, credit notes) |
| `pos` | Point of Sale | Tills, shifts, cash-up, receipts, offline mode, payment methods | Yes (sales, cash-up) |
| `proc` | Procurement | Requisitions, RFQs/tenders, supplier management, purchase orders, goods received, supplier invoices, 3-way match | Yes (supplier invoices) |
| `inv` | Inventory management | Items, warehouses/stores, stock movements, transfers, counts, valuation (FIFO / weighted average), reorder levels | Yes (stock valuation) |
| `fa` | Fixed assets | Asset register, acquisition, depreciation runs, revaluation, transfers, disposal | Yes (depreciation, disposal) |
| `hr` | HR and statutory control | Staff records, org structure, leave, attendance, performance, training, discipline, **payroll**, statutory deductions and returns (rules configured per country), payslips | Yes (payroll) |
| `legal` | Legal | Contracts register and renewals, cases/litigation, compliance obligations, legal fees | Yes (legal fees via AP) |
| `edms` | Electronic Document Management | Document storage, folders, versioning, metadata, OCR, retention, e-signature hooks, attachments for every other module | No |
| `rpt` | Reporting | Report catalogue, report engines, scheduling, BI dashboards (section 11) | No |

Notes:
- **Payroll sits inside `hr`** because statutory control and payroll share the same staff and rules. It can still be licensed as a separate feature (`hr.payroll`).
- **`edms` is a platform service**: every module attaches documents through `Edms.Contracts`, never by storing files itself.
- **Statutory rules (tax bands, pension, health and social contributions)** are **configuration with effective dates**, never hard-coded, so one build serves several countries.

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
      Zen36.Modules.Ledger/         <- fin: chart of accounts, GL, posting engine, periods, AR/AP, cash and bank
        Domain/        (Models)
        Application/   (Dtos/, Interfaces/, Services/, Validators/)
        Infrastructure/(Repositories/Ef/, Repositories/StoredProc/, Configurations/, Migrations/)
        Api/           (Controllers/)
        LedgerModule.cs   <- registers this module's services/routes if licensed
        Contracts/        <- the ONLY public surface other modules may use (interfaces + integration events)
      Zen36.Modules.Crm/
      Zen36.Modules.Sales/
      Zen36.Modules.Pos/
      Zen36.Modules.Procurement/
      Zen36.Modules.Inventory/
      Zen36.Modules.FixedAssets/
      Zen36.Modules.Hr/              <- includes payroll + statutory
      Zen36.Modules.Legal/
      Zen36.Modules.Edms/
      Zen36.Modules.Reporting/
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

### Same shape in Java (Java 25 LTS + Spring Boot 4.x)

| .NET | Java (Spring Boot) |
|---|---|
| Module project | Spring Modulith module (package per module) or Maven/Gradle module |
| Domain models | Plain Java classes/records (no JPA annotations in domain if possible) |
| DTOs | Java `record`s |
| Interfaces (ports) | Java interfaces in `application` package |
| Repositories | Spring Data JPA / JdbcTemplate adapters in `infrastructure` |
| Services | `@Service` classes |
| Controllers | `@RestController` |
| SharedKernel | `shared-kernel` module |
| Architecture tests | ArchUnit / Spring Modulith verification |

### Can it be used almost exactly the same in Java?

**Yes.** Target **Java 25 (current LTS)** with **Spring Boot 4.x**. The structure maps nearly one to one:

- **Spring Modulith** was made for exactly this modular-monolith style. It checks module boundaries in tests, the way ArchUnit / NetArchTest do, and has built-in module events with an outbox.
- **Virtual threads** (Java 21+) give the same cheap concurrency that .NET gets from async/await, without async code everywhere.
- Records = DTOs, interfaces = ports, `@Service` / `@RestController` = services / controllers. Spring DI works like .NET DI.

The differences are tooling, not architecture:

| Concern | .NET | Java |
|---|---|---|
| Migrations | EF Core migrations / DbUp | Flyway |
| Querying | LINQ + EF Core, Dapper for raw SQL | Spring Data JPA, jOOQ or JdbcTemplate for raw SQL |
| Validation | FluentValidation | Jakarta Bean Validation |
| Background jobs | Hosted services / Quartz.NET | `@Scheduled` / Quartz |

Both generate their DTOs from the same OpenAPI contract and pass the same contract tests, so the frontend can't tell them apart.

---

## 8. Architecture diagrams

These are Mermaid diagrams. They render in GitHub, GitLab and VS Code (with a Mermaid preview extension).

### 8.1 System overview

```mermaid
flowchart LR
  U["Users (browser)"] --> FE["Next.js frontend"]
  FE --> BFF["Next.js BFF (route handlers)"]
  BFF -->|"OpenAPI contract"| HOST

  subgraph CORE["Core backend: .NET or Java, never both"]
    HOST["Host: auth, licensing, ProblemDetails"]
    LED["Ledger (posting engine)"]
    HR["HR / staff"]
    PAY["Payroll"]
    PRC["Procurement"]
    HOST --> LED
    HOST --> HR
    HOST --> PAY
    HOST --> PRC
  end

  CORE --> PG[("PostgreSQL: one schema per module")]
  CORE -->|"integration events (outbox)"| BUS{{"Event bus"}}
  BUS --> NODE["Node helper: realtime, notifications, webhooks"]
  BUS --> PY["Python helper: reports, imports, AI"]
  PY -->|"REST via contract"| HOST
  NODE -->|"websocket push"| FE
  AIC["AI assistants / agents"] --> MCP["MCP server"]
  MCP -->|"REST via contract"| HOST
```

### 8.2 Layers inside one module

```mermaid
flowchart TB
  API["Api: Controllers"] --> APP["Application: DTOs, Interfaces, Services"]
  APP --> DOM["Domain: Models"]
  INF["Infrastructure: Repositories (EF Core / Stored procs)"] --> APP
  INF --> DOM
  APP -.-> SK["SharedKernel"]
  DOM -.-> SK
  INF --> DB[("Module's own schema")]
```

### 8.3 How modules talk to each other

```mermaid
flowchart LR
  PAY["Payroll module"] -->|"IPostingService (Ledger.Contracts)"| LED["Ledger module"]
  PRC["Procurement module"] -->|"PurchaseInvoiceApproved event"| BUS{{"Event bus"}}
  BUS --> LED
  LED --> PE["Posting engine"]
  PE --> J[("ledger schema")]
```

### 8.4 Deployment modes (same code)

```mermaid
flowchart TB
  subgraph A["Mode A: modular monolith (default)"]
    H1["One host process. Licensed modules switched on: Ledger, HR, Payroll, Procurement"]
    H1 --> DB1[("PostgreSQL")]
  end

  subgraph B["Mode B: chosen modules split into services"]
    GW["API gateway"]
    H2["Core host: Ledger + HR"]
    H3["Payroll service (same module code, own host)"]
    H4["Procurement service (same module code, own host)"]
    MQ{{"Message broker"}}
    GW --> H2
    GW --> H3
    GW --> H4
    H3 -->|"events"| MQ
    H4 -->|"events"| MQ
    MQ --> H2
  end
```

### 8.5 AI suggests, a human approves

```mermaid
sequenceDiagram
  participant User
  participant FE as Next.js
  participant PY as Python AI service
  participant CORE as Core backend
  User->>FE: Upload supplier invoice PDF
  FE->>PY: Extract invoice
  PY->>CORE: Create DRAFT purchase invoice (via contract)
  CORE-->>FE: Draft ready for review
  User->>FE: Check and approve
  FE->>CORE: Approve (maker-checker rules apply)
  CORE->>CORE: Posting engine writes the journal
```

---

## 9. Node / Python helpers, AI and optimisation

### How helpers plug in

The core never needs to know what language a helper is written in. Helpers connect in only three ways:

1. **Synchronous:** they call the core's **REST API**, the same OpenAPI contract the frontend uses, with a generated client (TypeScript for Node, Python for Python).
2. **Asynchronous:** they subscribe to **integration events** the core publishes through an **outbox** (written in the same DB transaction, then sent to the bus). Events are versioned JSON with a documented schema in `contracts/events/`.
3. **Auth:** each helper gets its own **service identity** (OAuth2 client-credentials) with limited scopes, exactly like a user role. It never connects with a shared DB password.

Helpers **never read or write the core's tables directly**, and **never post to the ledger**. They go through the API like anyone else.

### AI integration (built in from the start, kept safe)

| Use | Where it runs |
|---|---|
| Invoice / receipt / CV extraction (PDF → draft record) | Python AI service |
| Ask-your-data assistant ("payroll cost by department last quarter") | Python service or the core (Microsoft.Extensions.AI in .NET, Spring AI in Java) |
| Anomaly detection (odd journals, duplicate supplier invoices, payroll outliers) | Python service, reading via API or a read replica |
| Forecasting (cash flow, budget vs actual, procurement demand) | Python service |
| Semantic search over documents and policies | PostgreSQL **pgvector** extension, so no separate vector DB at first |
| External AI agents using ZEN36 | An **MCP server** exposing chosen API operations as tools, generated from the OpenAPI contract, using the caller's permissions |

AI rules:
- **AI only creates drafts or suggestions.** A human approves anything that changes money, staff or stock (diagram 8.5).
- AI calls go through the **same permissions and licence checks** as users. AI is a licensable module too.
- Every AI action is **audit logged** (who asked, what model, what it proposed, who approved).
- The model provider sits behind an interface, so a customer can choose cloud or on-premise models.

### Optimisation options (switch on only when needed)

| Option | When |
|---|---|
| Response caching / Redis | Hot reference data (chart of accounts, settings, entitlements) |
| PostgreSQL read replica | Heavy reports and AI reads, kept away from posting |
| Materialised views / read models (CQRS-lite) | Trial balance, dashboards, aged AR/AP |
| Table partitioning by period | Journal lines once the ledger gets large |
| Background job runner | Payroll runs, period close, imports, report generation |
| gRPC between split services | Only for hot internal calls in Mode B |
| Native AOT (.NET) / GraalVM native image (Java) | Small, fast-starting helper-style services |

---

## 10. Microservices: modules on or off per client

### Short answer

**Yes, the architecture allows it, and it's designed so you don't have to pay the microservice cost until a client needs it.**

Note that **switching modules on or off does not need microservices.** Licensing (section 6) already does that inside one process. Microservices are for **scaling, isolation or a client's infrastructure policy**, e.g. "run payroll on a separate server".

### Why a module can be pulled out later

Each module already follows the rules a microservice needs:
- It owns its **own schema**, with no shared tables.
- It talks to other modules only through **Contracts** (interfaces) and **integration events**.
- It registers itself (`XxxModule.cs`), so any host can load it.

To split a module out:
1. Create a small host project that loads only that module.
2. Swap the in-process `Contracts` implementation for an **HTTP/gRPC client** with the same interface. The calling code doesn't change.
3. Swap the **in-process event bus** for a real **message broker** (RabbitMQ to start). The outbox already guarantees delivery.
4. Move the module's schema to its own database if isolation is required.
5. Put an **API gateway** (YARP for .NET, Spring Cloud Gateway for Java) in front, so the frontend still sees one API.

### Rules for split mode

- **The Ledger stays one service.** It is the single owner of postings and balances.
- **No distributed transactions.** Cross-module work uses events + outbox, with compensating actions (a saga) if a step fails. E.g. procurement approves an invoice → event → ledger posts it. If posting fails, the invoice is flagged, never left half-done.
- Every event handler must be **idempotent** (safe to receive twice).
- **Observability first:** correlation IDs and OpenTelemetry tracing across all services, Node and Python included.
- The broker library stays behind our own `IEventBus` interface. Check licences: some popular .NET messaging libraries moved to commercial licences recently.

---

## 11. Reporting: pluggable engines

### Short answer

**Yes. Reporting is a module (`rpt`) with a single `IReportEngine` interface and swappable engine adapters**, the same ports-and-adapters idea as the database layer. A customer can use one engine or several side by side (e.g. PDF documents from one engine, dashboards from a BI tool), and changing engine never touches business code.

### Three kinds of reports, three kinds of engines

| Kind | Examples | Engine type |
|---|---|---|
| **Documents** (pixel-exact, printable) | Invoices, receipts, payslips, purchase orders, statutory forms, asset tags, contracts | Template-based PDF engine |
| **Operational / financial reports** (tables with filters, exports) | Trial balance, P&L, balance sheet, aged AR/AP, stock valuation, payroll register, depreciation schedule | Same PDF engine + Excel/CSV export, or rendered in the Next.js UI as grids |
| **Analytics / dashboards** (interactive, self-service) | KPIs, trends, drill-down, management packs | Embedded BI tool |

### Engine options (adapters)

| Engine | Stack | Licence (check before use) | Fit |
|---|---|---|---|
| **HTML templates + Gotenberg** (headless Chromium → PDF) | Any: runs as a Docker service | MIT | **Recommended default for documents.** The same HTML/CSS templates work from .NET, Java, Node or Python, so it keeps backend parity |
| **QuestPDF** | .NET | Free community tier for small companies, paid above a revenue threshold | Code-first, very fast PDFs in .NET |
| **FastReport Open Source** | .NET | MIT (paid editions have a designer) | Classic banded reports with a visual designer |
| **JasperReports** + Jaspersoft Studio | Java | Open source (check the current version's terms) | Classic banded reports for the Java backend |
| **ClosedXML** / **Apache POI** | .NET / Java | MIT / Apache 2.0 | Excel exports |
| **Apache Superset** | Python (runs beside us) | Apache 2.0 | **Recommended default for dashboards.** Embeddable, row-level security, fits the Python helper |
| **Metabase** | Java (runs beside us) | AGPL open source edition, paid for white-label embedding | Easiest self-service BI for business users |
| **Power BI Embedded** | Microsoft cloud | Commercial | For customers already on Microsoft |
| **Commercial suites** (DevExpress, Telerik, Stimulsoft) | .NET and/or Java/JS | Commercial | If a customer pays for designer-heavy reporting |

### How it works

```mermaid
flowchart LR
  FE["Next.js: report catalogue, parameters, viewer"] --> API["rpt module API"]
  API --> CAT["Report catalogue (definitions per module)"]
  API --> JOB["Report job runner (sync or background)"]
  JOB --> DATA["Report data providers"]
  DATA --> RV[("reporting schema: views / functions on read replica")]
  JOB --> ENG{"IReportEngine"}
  ENG --> G["HTML + Gotenberg adapter"]
  ENG --> Q["QuestPDF / FastReport adapter (.NET)"]
  ENG --> JR["JasperReports adapter (Java)"]
  ENG --> X["Excel / CSV adapter"]
  JOB --> OUT["Output stored in EDMS + download / email / schedule"]
  FE --> BI["Embedded BI dashboards (Superset / Metabase / Power BI)"]
  BI --> RV
```

1. **Report catalogue.** Every module declares its reports in a manifest: ID, name, parameters, permissions, licence (module) required, data provider, default engine, template, and output formats (PDF / Excel / CSV / HTML).
2. **Data is separate from layout.** A **data provider** returns a typed dataset; the **engine** only lays it out. The same dataset can be shown as a PDF, an Excel file or a UI grid.
3. **Reporting schema.** Report data comes from **views and functions in a `reporting` schema** in PostgreSQL, run on a read replica when there is one. This is also the natural home for customers who want "logic in SQL" (section 5): support staff can read and tune report SQL without touching the posting engine.
4. **Templates are files**, versioned in git (`reports/templates/`), and can be overridden per customer (logo, layout, language) without code changes.
5. **Jobs.** Small reports run immediately; big ones (payroll register, year-end packs) run as **background jobs** with progress, and the file is saved to **EDMS** with an audit entry.
6. **Scheduling and delivery.** Schedule any report (e.g. aged AR every Monday) and deliver it to EDMS, email or a download link.
7. **Security.** Report permissions follow module licences and user roles. **Row-level security** (branch, department, company) is applied in the data provider, and passed into BI tools through signed embed tokens, so a branch manager only sees their branch everywhere.
8. **AI on top.** The ask-your-data assistant (section 9) queries the same `reporting` views, so it uses the same security and definitions as the official reports.

### Rules

- Business modules **never** reference an engine library directly. They only declare reports and data providers.
- **Financial statements come from the ledger only** (via reporting views), never recalculated from sub-modules, so all reports agree with the trial balance.
- Each engine adapter has **golden-file tests** (render a known dataset, compare to the expected output).
- Default stack to start: **HTML + Gotenberg for documents, ClosedXML for Excel, Superset for dashboards**. Add others only when a customer asks.

---

## 12. Proposed repo layout

```
ZEN36/
  plan.md
  references/           <- cloned, de-gitted reference repos (read only)
  contracts/            <- OpenAPI spec, event schemas (contracts/events), shared API test suite
  frontend/             <- Next.js app (+ BFF)
  backends/
    dotnet/             <- ASP.NET Core core (built first)
    java/               <- Spring Boot shell only: skeleton + generated contract stubs, filled in later
    node/               <- optional helper: realtime, notifications, webhooks
    python/             <- optional helper: reports, imports, AI
    mcp/                <- optional MCP server for AI agents (generated from the contract)
    gateway/            <- API gateway, only for split (microservice) mode
  db/                   <- per-dialect migrations, optional procedures, reporting views
  reports/              <- report templates (HTML/PDF/Excel), per-customer overrides, golden test outputs
  infra/                <- docker-compose: PostgreSQL, Gotenberg, Superset, broker (when used)
  modules/              <- module registry: one manifest per module (id, deps, permissions, menus)
  docs/                 <- domain notes (chart of accounts, posting rules, modules)
```

---

## 13. Phases

1. **References:** clone, fill in `SOURCES.md`, remove `.git`. Study and write `docs/` notes on GL, posting rules, chart of accounts and the module list.
2. **Domain and contract:** define the accounting core (accounts, journals, periods, posting, reversal) and the first modules in the OpenAPI spec.
3. **Frontend shell:** Next.js app, auth, layout, navigation, generated API client, BFF.
4. **First backend:** build the .NET core with EF Core + Npgsql on PostgreSQL. Make the contract tests pass. Keep the Java shell compiling against the generated contract stubs.
5. **Java backend (later):** fill in the Java shell against the same contract and the same tests, when a customer needs it.
6. **DB adapters:** add the other dialects, then the SP adapter for the agreed modules.
7. **Module licensing:** module registry, signed entitlements, backend and frontend enforcement, industry setup templates.
8. **Industry packs:** first pack for the first real customer (school, hospital, or the bank back-office template).
9. **Helpers:** Node and Python services, only when a customer needs them.
10. **Reporting:** `rpt` module, catalogue, HTML + Gotenberg documents, Excel export, reporting views, then embedded Superset dashboards.
11. **AI:** document extraction to drafts, ask-your-data, pgvector search, MCP server, all behind permissions and audit.
12. **Split mode:** gateway + message broker, splitting out the first module only when a client needs it.

---

## 14. Open decisions

- [ ] Which modules ship first from the catalogue in section 6 (finance + HR/payroll + procurement suggested)?
- [x] Default database for development: **PostgreSQL** (see section 0).
- [x] Which core first: **.NET** (see section 0).
- [ ] Auth approach (own identity service vs Keycloak / Entra / other)?
- [ ] Multi-tenant (one install, many companies) or one install per customer?
- [ ] Final list of reference repos after checking licences.
- [ ] Which industry pack first: school, hospital or bank back-office?
- [ ] For banks: do we need a GL interface to their core banking system, or is ZEN36 fully standalone?
- [ ] Licence format (signed file vs licence server) and who issues it.
- [ ] Message broker for split mode (RabbitMQ to start?) and event bus library (check licences).
- [ ] First AI use case to ship (invoice extraction is the suggested start).
- [ ] AI model hosting: cloud provider, on-premise, or customer's choice?
- [ ] Reporting defaults: confirm HTML + Gotenberg (documents), ClosedXML (Excel), Superset (dashboards).
- [ ] Which countries' statutory rules go in first?
