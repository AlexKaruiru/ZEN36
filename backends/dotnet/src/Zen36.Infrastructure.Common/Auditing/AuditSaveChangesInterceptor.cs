using System.Diagnostics;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Metadata;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Infrastructure.Common.Auditing;

/// <summary>
/// On every save: stamps <see cref="IAuditable"/> entities (created/modified by and at), turns deletes of
/// <see cref="ISoftDeletable"/> entities into soft deletes, and writes one <see cref="AuditLogEntry"/> per
/// change in the same transaction. Fails the save if no user is signed in, so nothing is stamped anonymously.
/// </summary>
public sealed class AuditSaveChangesInterceptor(ICurrentUser currentUser, IClock clock) : SaveChangesInterceptor
{
    private static readonly HashSet<string> StampProperties =
    [
        nameof(IAuditable.CreatedBy), nameof(IAuditable.CreatedAt), nameof(IAuditable.ModifiedBy), nameof(IAuditable.ModifiedAt),
        nameof(ApprovableEntity.Maker),
    ];

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Apply(eventData.Context);
        return result;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        Apply(eventData.Context);
        return ValueTask.FromResult(result);
    }

    private void Apply(DbContext? context)
    {
        if (context is null)
        {
            return;
        }

        var editedRecords = new HashSet<Guid>();
        foreach (var entry in context.ChangeTracker.Entries<ApprovableEntity>().ToList())
        {
            var edited = entry.Entity.TakeEdited();
            if (edited && entry.State != EntityState.Added)
            {
                editedRecords.Add(entry.Entity.Id);
            }

            // An edit of child rows only (a role's permissions, a budget's lines) leaves the record itself unchanged:
            // mark it changed, so it is stamped and logged below.
            if (edited && entry.State == EntityState.Unchanged)
            {
                entry.Property(nameof(IAuditable.ModifiedBy)).IsModified = true;
            }

            // Not on other changes: they must not hide who entered what waits for approval.
            if (entry.State == EntityState.Added || (edited && entry.State == EntityState.Modified))
            {
                Set(entry, nameof(ApprovableEntity.Maker), currentUser.UserName);
            }
        }

        var entries = context.ChangeTracker.Entries()
            .Where(e => e.Entity is IAuditable && e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .ToList();

        if (entries.Count == 0)
        {
            return;
        }

        var user = currentUser.UserName;
        if (string.IsNullOrWhiteSpace(user))
        {
            throw new InvalidOperationException("Cannot save audited changes without a signed-in user.");
        }

        var now = clock.UtcNow;
        var traceId = Activity.Current?.TraceId.ToString();
        var log = new List<AuditLogEntry>();

        foreach (var entry in entries)
        {
            var action = entry.State switch
            {
                EntityState.Added => AuditAction.Created,
                EntityState.Deleted => AuditAction.Deleted,
                _ => AuditAction.Modified,
            };

            var (oldValues, newValues) = Snapshot(entry, entry.Entity is ApprovableEntity r && editedRecords.Contains(r.Id));

            switch (entry.State)
            {
                case EntityState.Added:
                    Set(entry, nameof(IAuditable.CreatedBy), user);
                    Set(entry, nameof(IAuditable.CreatedAt), now);
                    break;

                case EntityState.Deleted when entry.Entity is ISoftDeletable:
                    entry.State = EntityState.Modified;
                    Set(entry, nameof(ISoftDeletable.IsDeleted), true);
                    Set(entry, nameof(ISoftDeletable.DeletedBy), user);
                    Set(entry, nameof(ISoftDeletable.DeletedAt), now);
                    break;

                case EntityState.Modified:
                    Set(entry, nameof(IAuditable.ModifiedBy), user);
                    Set(entry, nameof(IAuditable.ModifiedAt), now);
                    break;
            }

            log.Add(new AuditLogEntry
            {
                EntityType = entry.Metadata.ClrType.Name,
                EntityId = entry.Entity is Entity e ? e.Id : Guid.Empty,
                Action = action,
                ChangedBy = user,
                ChangedAt = now,
                OldValues = oldValues,
                NewValues = newValues,
                TraceId = traceId,
            });
        }

        context.Set<AuditLogEntry>().AddRange(log);
    }

    /// <summary>Changed properties only (all of them for create/delete), excluding the stamps themselves.</summary>
    /// <remarks>
    /// Lines are not audited on their own. When an edit replaces them, the log of the record keeps the ones that went and the
    /// ones that came, per kind of line, so it still shows what was there before.
    /// </remarks>
    private static (string? Old, string? New) Snapshot(EntityEntry entry, bool withLines)
    {
        var props = entry.Properties
            .Where(p => !StampProperties.Contains(p.Metadata.Name) && p.Metadata.PropertyInfo?.IsDefined(typeof(NotLoggedAttribute), false) != true).ToList();

        Dictionary<string, object?>? Collect(Func<PropertyEntry, bool> include, Func<PropertyEntry, object?> value) =>
            props.Where(include).ToDictionary(p => p.Metadata.Name, value) is { Count: > 0 } d ? d : null;

        var oldValues = entry.State switch
        {
            EntityState.Modified => Collect(p => p.IsModified, p => p.OriginalValue),
            EntityState.Deleted => Collect(_ => true, p => p.OriginalValue),
            _ => null,
        };

        var newValues = entry.State switch
        {
            EntityState.Added => Collect(_ => true, p => p.CurrentValue),
            EntityState.Modified => Collect(p => p.IsModified, p => p.CurrentValue),
            _ => null,
        };

        if (withLines)
        {
            oldValues = AddLines(oldValues, entry, EntityState.Deleted, p => p.OriginalValue);
            newValues = AddLines(newValues, entry, EntityState.Added, p => p.CurrentValue);
        }

        return (Serialize(oldValues), Serialize(newValues));
    }

    private static Dictionary<string, object?>? AddLines(
        Dictionary<string, object?>? values, EntityEntry record, EntityState state, Func<PropertyEntry, object?> value)
    {
        foreach (var children in record.Collections)
        {
            var link = ((INavigation)children.Metadata).ForeignKey;
            var lines = record.Context.ChangeTracker.Entries()
                .Where(e => e.State == state && e.Entity is not IAuditable && e.Metadata == link.DeclaringEntityType
                    && Equals(value(e.Property(link.Properties[0].Name)), record.Property(link.PrincipalKey.Properties[0].Name).CurrentValue))
                .Select(e => e.Properties.Where(p => !p.Metadata.IsPrimaryKey() && !link.Properties.Contains(p.Metadata))
                    .ToDictionary(p => p.Metadata.Name, value))
                .ToList();
            if (lines.Count > 0)
            {
                (values ??= [])[children.Metadata.Name] = lines;
            }
        }

        return values;
    }

    private static string? Serialize(Dictionary<string, object?>? values) => values is null ? null : JsonSerializer.Serialize(values);

    // Stamps have private setters on the entity; EF writes them through the property entry.
    private static void Set(EntityEntry entry, string property, object? value) => entry.Property(property).CurrentValue = value;
}
