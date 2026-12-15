# Base classes and audit trail

## Pick a rung

| Inherit from | You get | Use for | Example |
|---|---|---|---|
| `Entity` | `Id` (UUID v7) | Child rows, immutable records, lookups that need no who/when | `JournalLine` |
| `AuditableEntity` | + `CreatedBy/At`, `ModifiedBy/At`, every change in `audit_log` | Most business records | `Account`, `JournalEntry` |
| `SoftDeletableEntity` | + `IsDeleted`, `DeletedBy/At`, delete hidden by a query filter, "only the creator deletes" | Master data people may delete | (staff, suppliers…) |
| `ApprovableEntity` | + maker-checker: `Status` (Draft/Pending/Approved/Rejected/Returned), `VerifiedBy/At`, `VerifierRemarks` | Records a second person must approve | (payroll runs, policies, purchase orders…) |

Rule of thumb: start at `AuditableEntity`. Go down to `Entity` only for children of an audited parent.
Go up only when the business really needs soft delete or a checker.

## What happens automatically (no code in services)

`AuditSaveChangesInterceptor` (Infrastructure.Common) runs on every `SaveChanges`:
- **Added** → stamps `CreatedBy/CreatedAt`.
- **Modified** → stamps `ModifiedBy/ModifiedAt`.
- **Deleted** on a soft-deletable → turned into an update with `IsDeleted/DeletedBy/DeletedAt`.
- Writes one `AuditLogEntry` per change to **the module's own** `<schema>.audit_log`, in the same
  transaction, with only the changed fields as JSON (`old_values`, `new_values`) and the request trace id.
- **No signed-in user → the save fails.** Nothing is ever stamped "Guest".

Every module DbContext inherits `ModuleDbContext`, which adds `audit_log`, the column lengths, enum-as-text
for `Status`, and the soft-delete query filter.

## Maker-checker rules (`ApprovableEntity`)
- New records start **Pending** (call `StartAsDraft()` in the factory to start as Draft, then `Submit()`).
- Any domain method that edits the record calls `MarkEdited()` → back to Pending, verification cleared.
- `Approve / Reject / Return` only from Pending, and **the checker can't be the last maker** (`audit.maker_cannot_check`).
- `AutoApprove(user, reason, now)` for entities that skip the checker; the reason is kept in the remarks.
  Such entities override `BlockDeleteWhenApproved => false`, or their creator could never delete them.
- `EnsureCanDelete(user)`: only the creator, and not once approved, unless the user has
  `core.records.delete_any` (`AuditPermissions.BypassOwnerDelete`). Modules add their own "in use" checks.
- Remarks are capped at 500 characters in code, so a long remark can never fail the save.

## Where this came from

Built from a team "Utils/Common" folder from an earlier .NET project (reviewed 2026-12-15, then removed).

**Kept, in a better shape**
- The base-class ladder (`DataPK` → `Audittrail`) → `Entity` → `AuditableEntity` → `SoftDeletableEntity` → `ApprovableEntity`.
- Maker-checker statuses and the auto-approve variants (with the reason written into remarks).
- "Delete only what you created, and only before approval", with a bypass permission for senior roles.
- Reject saves when the user is missing instead of stamping a default.
- Activity log with previous/updated versions, module and trace → `audit_log` with old/new JSON.

**Changed**
- Stamping was done by hand in every service (`POSTAudit`, `MODIFYAudit`…), easy to forget → automatic in the interceptor.
- `'Y'/'N'` char flags next to the timestamps → a bool (`IsDeleted`) or an enum (`Status`) plus the timestamp.
- Three near-identical audit base classes (PENDING vs DRAFT default, one without an Id) → one ladder, initial status chosen per entity.
- User held in static `AsyncLocal` (`RequestContext`) → injected `ICurrentUser` (testable, no hidden state).
- Audit sent over HTTP to another service, fire-and-forget (lost if the call failed) → written in the same transaction.
- Errors thrown as exceptions → `Result` with stable codes, turned into ProblemDetails.

**Lessons recorded (bugs the old code hit)**
- `VerifierRemarks nvarchar(50)` with a 53-character auto-approve message made every save of one entity
  fail with a truncation error → remarks are 500 long and capped in code.
- Codes generated as `MAX(id) + 1` with an in-process semaphore repeat under two servers or two
  instances → use a database sequence or a locked counter row (see `EfJournalRepository.NextNumberAsync`).
- A join keyed on the wrong column created duplicate master rows per child → configure relationships
  explicitly in `Configurations/` and test them in integration tests.

**Not taken**
- `EntityResponse`/`ResponseService` wrapper (upper-cased messages, 302 for "found", 417 for errors): we return
  plain DTOs and ProblemDetails, which is what the OpenAPI contract promises.
- Hardcoded encryption key/IV in a constants file: secrets never live in code.
- JWT/auth helpers: authentication is an open decision (plan.md §14).
- `BulkProcessing` (per-item results for a batch): good idea for imports; rebuild it when imports exist.
- Startup check that required stored procedures exist: good idea; add as a health check if we ship procedures.
