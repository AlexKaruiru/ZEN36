---
name: zen-new-module
description: Scaffold a new ZEN36 backend module (e.g. Procurement, Hr, Inventory) the standard way - project, layers, own PostgreSQL schema, ModuleDbContext, IModule registration, licence code, manifest, architecture-test entry, first migration. Use when the user asks to add or start a module.
---

# /zen-new-module <ModuleName> <code>

Example: `/zen-new-module Hr hr` (codes: plan.md §6). The Ledger (`src/Modules/Zen36.Modules.Ledger`) is the
template: copy its shape, not its business code. Don't read other folders.

1. **Contract:** add a tag and the first paths/schemas to `contracts/openapi.yaml` (or leave a stub tag).
2. **Project** `backends/dotnet/src/Modules/Zen36.Modules.<ModuleName>/Zen36.Modules.<ModuleName>.csproj`:
   copy the Ledger csproj (FrameworkReference AspNetCore, FluentValidation + DI extensions, EF Design
   private, refs to SharedKernel + Infrastructure.Common, the `EmbeddedResource` of
   `$(RepoRoot)db/postgres/migrations/<schema>/*.sql` with `LogicalName="migrations/<schema>/..."`). Then
   `dotnet sln backends/dotnet/Zen36.slnx add <csproj>`.
   Folders: `Domain/`, `Application/{Dtos,Interfaces,Services,Validators}/`,
   `Infrastructure/{Configurations,Repositories/Ef,EfModelHistory}/`, `Api/Controllers/`, `Contracts/`.
3. **DbContext** `Infrastructure/<ModuleName>DbContext.cs`: inherits `ModuleDbContext`,
   `SchemaName = "<code or name>"`, `ConfigureModel` applies configurations from the assembly. Add a
   `<ModuleName>DesignTimeFactory` like `LedgerDesignTimeFactory`.
4. **Entry point** `<ModuleName>Module.cs` implementing `IModule` (`Code`, `Name`, `Register` with
   `AddModuleDbContext`, repositories, services, `AddValidatorsFromAssemblyContaining`; `MigrateAsync` =
   `services.RunSqlMigrationsAsync(typeof(<ModuleName>Module).Assembly, <ModuleName>DbContext.SchemaName, ct)`).
   Add `new <ModuleName>Module()` to `AddZen36Modules(...)` in `src/Zen36.Host/Program.cs`, a project reference
   from the Host, and the code to `Licensing:EnabledModules` in `appsettings.json` only if it should be on by default.
5. **Money:** the module never writes journals. It references Ledger **only** via
   `Zen36.Modules.Ledger.Contracts` (`IPostingService`, posting by account code; `IChartOfAccounts` to check
   account codes in setup). Copy Fixed assets' `FaPoster` pattern: inside the module's transaction, lock the
   document, post with `IdempotencyKey = "<code>:<recordType>:<id>"`, then mark posted and apply effects; a ledger
   refusal is stored as `PostingError` (committed) and a `/post` endpoint retries. No distributed transactions.
6. **Manifest** `modules/<code>.json` (copy `fin.json`) and a row in `modules/README.md`.
7. **Architecture tests:** add the assembly to `Modules` in `tests/Zen36.ArchitectureTests/ArchitectureRules.cs`
   (that also turns on the cross-module rule). Add a unit-test folder for the module.
8. **First migration:** `.\tools\zen.ps1 migration <ModuleName> Initial` → `db/postgres/migrations/<schema>/001_initial.sql`.
   Add a `SchemaTests` case for the new DbContext in `tests/Zen36.IntegrationTests/SchemaTests.cs`.
9. `.\tools\zen.ps1 build` + `.\tools\zen.ps1 test`, then `arch-reviewer` on the new folder. Add a row to
   `docs/TEST_LOG.md`. Report; don't commit.
10. Entities and endpoints next: `/zen-add-entity`, `/zen-add-endpoint`.
