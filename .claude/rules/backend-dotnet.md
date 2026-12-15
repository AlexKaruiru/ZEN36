---
paths:
  - "backends/dotnet/**"
---

# .NET backend rules (detail: plan.md §7)

- **Layers per module:** `Domain/` (models, no EF or ASP.NET references) → `Application/` (Dtos, Interfaces,
  Services, Validators) → `Infrastructure/` (Repositories/Ef, Repositories/StoredProc, Configurations,
  Migrations) → `Api/` (thin Controllers). `Contracts/` is the module's only public surface.
- **Controllers are thin:** validate, call one service, return a DTO. Never touch a repository or DbContext.
- **Services return `Result`/`Error`;** the Host maps them to ProblemDetails. Don't throw for expected failures.
- **Pick the entity base class** from the ladder `Entity` → `AuditableEntity` → `SoftDeletableEntity` →
  `ApprovableEntity` (see `src/Zen36.SharedKernel/Auditing/README.md`). Never set audit stamps by hand: the
  save interceptor does it and writes `audit_log`. Module DbContexts inherit `ModuleDbContext`.
- **Schema = SQL files** in `db/postgres/migrations/<schema>` (embedded in the module, applied by `SqlMigrator`).
  EF is for data access only; `Infrastructure/EfModelHistory` is a diff engine for `zen.ps1 migration`, never run.
- **Commands:** `tools/zen.ps1 build|test|migration <Module> <Name>|migrate`. Tests need `backends/dotnet` as the
  current folder (its `global.json` turns on Microsoft.Testing.Platform); the script handles it.
- **Shared code goes in `Zen36.SharedKernel`** only if two or more modules need it. No `Utils/` dumping ground.
- **One schema per module** (`ledger`, `hr`, `proc`…). Each module's DbContext maps only its own schema.
- **Cross-module calls** go through `<Module>.Contracts` interfaces or integration events (outbox). Never a
  `using` of another module's `Domain`/`Infrastructure`/`Application`.
- **Repositories are ports:** interface in `Application/Interfaces`, adapters in `Infrastructure/Repositories/*`.
  A stored-procedure adapter (Dapper) must pass the same tests as the EF adapter.
- **Libraries:** .NET 11 (EF Core 11, Npgsql 11, EFCore.NamingConventions for snake_case),
  FluentValidation, Serilog, Scalar (OpenAPI UI), xunit v3, Testcontainers, NetArchTest. Versions live only in
  `Directory.Packages.props`. Hand mapping for now (Mapperly if mapping grows); Dapper when a proc adapter
  appears. **Not** AutoMapper or MediatR.
- **Tests:** a new rule in Domain gets a unit test; a new repository gets an integration test against real
  PostgreSQL (Testcontainers). Breaking a layer rule must fail `Zen36.ArchitectureTests`.
- Async all the way; pass `CancellationToken`. Nullable reference types on. Warnings as errors.
- Keep the Java shell in mind: name things so a Spring Boot port maps one-to-one (plan.md §7, "Same shape in Java").
