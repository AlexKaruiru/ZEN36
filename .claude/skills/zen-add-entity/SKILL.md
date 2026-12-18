---
name: zen-add-entity
description: Add a new entity (table) to an existing ZEN36 .NET module the standard way, choosing the right base class (Entity, AuditableEntity, SoftDeletableEntity, ApprovableEntity), its EF configuration, a migration, the refreshed SQL script and tests. Use when the user asks for a new model, table or record type in a module.
---

# /zen-add-entity <Module> <EntityName>

Don't read the whole module first. Open only the files named here, and copy the pattern from the Ledger's
`Account` (audited) or `JournalLine` (Id only).

1. **Pick the rung** (ask the user if it isn't clear; detail in `backends/dotnet/src/Zen36.SharedKernel/Auditing/README.md`):
   - child row of an audited parent, or immutable → `Entity`;
   - normal business record → `AuditableEntity` (default);
   - users may delete it → `SoftDeletableEntity`;
   - a second person may need to approve it → `ApprovableEntity` (edits call `MarkEdited()`). Whether approval is
     needed is the client's choice per module: add `public const string RecordType = "<licence code>.<record>";` and
     have the service call `entity.ApplyApprovalPolicy(IApprovalPolicy, RecordType, currentUser, clock.UtcNow)` after
     create and after each edit (config section `Approvals`, see `ConfigApprovalPolicy`). Add approve/reject/return
     endpoints taking `ApprovalDecisionRequest`. Entities that never need approval: `AutoApprove(...)` and override
     `BlockDeleteWhenApproved => false`.
2. **Domain** `src/Modules/Zen36.Modules.<Module>/Domain/<EntityName>.cs`: private setters, private
   parameterless ctor for EF, a static `Create(...)` returning `Result<T>`, errors in `<Module>Errors`.
   Never set CreatedBy/ModifiedBy/Deleted*/Verified* stamps by hand: the interceptor does it.
   Money: `decimal`. Dates without time: `DateOnly`.
3. **EF config** in `Infrastructure/Configurations/`: table name snake_case plural, max lengths, enums
   `HasConversion<string>()`, money `HasPrecision(19, 4)`, indexes, relationships with `OnDelete(Restrict)`
   unless a child truly dies with its parent. Add a `DbSet` to the module's DbContext.
   Audit columns, soft-delete filter and Status lengths are configured by `ModuleDbContext`: don't repeat them.
4. **Migration:** `.\tools\zen.ps1 migration <Module> Add<EntityName>` writes the next
   `db/postgres/migrations/<schema>/NNN_add_<entity>.sql` from the model change. Read it: only this schema,
   no renames-as-drops, NOT NULL columns on existing tables have a default/backfill. Hand-written SQL (triggers,
   checks, data fixes) goes in the same file or the next numbered file. Never edit an applied file.
5. **Tests:** domain rules in `tests/Zen36.UnitTests/<Module>/`; anything database-specific in
   `tests/Zen36.IntegrationTests/` (trait `Category=Integration`).
6. `.\tools\zen.ps1 build` and `.\tools\zen.ps1 test` (fails if model and SQL drift; or use the `test-runner` agent). Report; don't commit.
7. If the entity is exposed through the API, continue with `/zen-add-endpoint`.
