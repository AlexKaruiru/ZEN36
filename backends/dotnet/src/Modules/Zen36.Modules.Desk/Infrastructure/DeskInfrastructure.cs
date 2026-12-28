using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Desk.Application;
using Zen36.Modules.Desk.Domain;
using Zen36.SharedKernel;

namespace Zen36.Modules.Desk.Infrastructure;

internal sealed class EfDeskStore(DeskDbContext db) : IDeskStore
{
    public async Task<List<T>> ListAsync<T>(Expression<Func<T, bool>>? where, CancellationToken cancellationToken)
        where T : Entity
    {
        IQueryable<T> query = db.Set<T>();
        return await (where is null ? query : query.Where(where)).ToListAsync(cancellationToken);
    }

    public Task<List<Ticket>> TicketsAsync(string? involving, bool withClosed, int take, CancellationToken cancellationToken) =>
        db.Set<Ticket>().AsNoTracking()
            .Where(t => (withClosed || t.Status != TicketStatus.Closed)
                && (involving == null || t.CreatedBy.ToLower() == involving || t.AssignedTo == involving
                    || t.Events.Any(e => (e.Kind == TicketEventKind.Created || e.Kind == TicketEventKind.Assigned) && e.To == involving)
                    || db.Set<TicketCategory>().Any(c => c.Id == t.CategoryId && c.EscalateTo == involving)))
            .OrderByDescending(t => t.OpenedAt).ThenByDescending(t => t.Id).Take(take).ToListAsync(cancellationToken);

    public Task<Ticket?> TicketAsync(Guid id, CancellationToken cancellationToken) =>
        db.Set<Ticket>().Include(t => t.Events).Include(t => t.Comments).Include(t => t.Files).AsSplitQuery().FirstOrDefaultAsync(t => t.Id == id, cancellationToken);

    public Task<List<Ticket>> DueAsync(DateTimeOffset now, DateTimeOffset? solvedBefore, CancellationToken cancellationToken) =>
        db.Set<Ticket>().Where(t =>
                (t.ResolvedAt == null && ((t.AnsweredAt == null && t.AnswerLateAt == null && t.AnswerBy <= now) || (t.EscalatedAt == null && t.DueAt <= now)))
                || (t.Status == TicketStatus.Resolved && t.StageSince <= solvedBefore))
            .OrderBy(t => t.DueAt).Take(200).ToListAsync(cancellationToken);

    public async Task<List<(TicketEvent Event, Ticket Ticket)>> EventsSinceAsync(DateTimeOffset since, CancellationToken cancellationToken) =>
        [.. (await (from e in db.Set<TicketEvent>().AsNoTracking()
                    join t in db.Set<Ticket>().AsNoTracking() on e.TicketId equals t.Id
                    where e.At >= since
                    orderby e.At
                    select new { e, t }).ToListAsync(cancellationToken)).Select(x => (x.e, x.t))];

    public async Task<long> NextNumberAsync(CancellationToken cancellationToken) =>
        (await db.Database.SqlQuery<long>($"SELECT nextval('desk.ticket_numbers') AS \"Value\"").ToListAsync(cancellationToken)).Single();

    public void Add<T>(T entity)
        where T : Entity => db.Set<T>().Add(entity);

    public void Remove<T>(T entity)
        where T : Entity => db.Set<T>().Remove(entity);

    public async Task RemoveTicketAsync(Guid id, CancellationToken cancellationToken)
    {
        // Read again by itself: EF refuses to remove a ticket whose events and comments it has in hand.
        db.ChangeTracker.Clear();
        db.Remove(await db.Set<Ticket>().SingleAsync(t => t.Id == id, cancellationToken));
    }

    public async Task<bool> TrySaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException ex) when (ex is DbUpdateConcurrencyException || ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            db.ChangeTracker.Clear();
            return false;
        }
    }
}

/// <summary>Files under Desk:StoragePath as &lt;first two characters&gt;/&lt;id&gt;, without their own name: nothing there can be run or guessed.</summary>
internal sealed class TicketFileStore(IOptionsMonitor<DeskOptions> options) : ITicketFileStore
{
    public bool IsReady => !string.IsNullOrWhiteSpace(options.CurrentValue.StoragePath);

    public async Task<long?> SaveAsync(Guid id, Stream content, long maxBytes, CancellationToken cancellationToken)
    {
        var path = PathOf(id);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        try
        {
            await using var target = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true);
            var buffer = new byte[81920];
            long size = 0;
            int read;
            while ((read = await content.ReadAsync(buffer, cancellationToken)) > 0)
            {
                if ((size += read) > maxBytes)
                {
                    return null;
                }

                await target.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
            }

            return size;
        }
        catch
        {
            Delete(id);
            throw;
        }
    }

    public Stream? Open(Guid id) => IsReady && File.Exists(PathOf(id)) ? new FileStream(PathOf(id), FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete, 81920, useAsync: true) : null;

    public void Delete(Guid id) => File.Delete(PathOf(id));

    // Ids are time ordered: the last characters spread them, the first would not.
    private string PathOf(Guid id) => Path.Combine(Path.GetFullPath(options.CurrentValue.StoragePath), id.ToString("N")[^2..], id.ToString("N"));
}

internal sealed partial class DeskWorker(IServiceScopeFactory scopes, ILogger<DeskWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(30));
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                try
                {
                    using var actor = SystemActor.Begin(DeskDeadlines.Actor);
                    await using var scope = scopes.CreateAsyncScope();
                    await scope.ServiceProvider.GetRequiredService<DeskDeadlines>().RunAsync(stoppingToken);
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    LogFailed(e.GetBaseException().Message);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // The API is stopping.
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "The deadlines of staff tickets could not be checked. {Reason}")]
    private partial void LogFailed(string reason);
}

internal sealed class TicketConfiguration : IEntityTypeConfiguration<Ticket>
{
    public void Configure(EntityTypeBuilder<Ticket> b)
    {
        b.ToTable("tickets");
        b.Ignore(x => x.IsOpen);
        b.Property(x => x.Number).HasMaxLength(20);
        b.Property(x => x.Title).HasMaxLength(Ticket.MaxTitle);
        b.Property(x => x.Description).HasMaxLength(Ticket.MaxText);
        b.Property(x => x.Severity).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.AssignedTo).HasMaxLength(100);
        b.Property(x => x.AnsweredBy).HasMaxLength(100);
        b.Property(x => x.ResolvedBy).HasMaxLength(100);
        b.Property(x => x.Resolution).HasMaxLength(Ticket.MaxText);
        b.Property(x => x.Version).IsConcurrencyToken();
        b.HasIndex(x => x.Number).IsUnique();
        b.HasIndex(x => x.OpenedAt);
        b.HasIndex(x => x.AssignedTo);
        b.HasIndex(x => x.CreatedBy);
        b.HasIndex(x => x.ResolvedAt);
        b.HasIndex(x => x.DueAt).HasFilter("resolved_at IS NULL");
        b.HasOne<TicketCategory>().WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<TicketStage>().WithMany().HasForeignKey(x => x.StageId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.Events).WithOne().HasForeignKey(x => x.TicketId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.Comments).WithOne().HasForeignKey(x => x.TicketId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.Files).WithOne().HasForeignKey(x => x.TicketId).OnDelete(DeleteBehavior.Restrict);
        b.Navigation(x => x.Events).UsePropertyAccessMode(PropertyAccessMode.Field);
        b.Navigation(x => x.Comments).UsePropertyAccessMode(PropertyAccessMode.Field);
        b.Navigation(x => x.Files).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class TicketEventConfiguration : IEntityTypeConfiguration<TicketEvent>
{
    public void Configure(EntityTypeBuilder<TicketEvent> b)
    {
        b.ToTable("ticket_events");
        b.Property(x => x.Id).ValueGeneratedNever(); // ids made in code: new rows on a tracked parent are inserts
        b.Property(x => x.Kind).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.By).HasColumnName("done_by").HasMaxLength(100);
        b.Property(x => x.At).HasColumnName("done_at");
        b.Property(x => x.From).HasColumnName("from_value").HasMaxLength(100);
        b.Property(x => x.To).HasColumnName("to_value").HasMaxLength(100);
        b.Property(x => x.Note).HasMaxLength(TicketEvent.MaxNote);
        b.HasIndex(x => x.At);
        b.HasIndex(x => x.To);
    }
}

internal sealed class TicketCommentConfiguration : IEntityTypeConfiguration<TicketComment>
{
    public void Configure(EntityTypeBuilder<TicketComment> b)
    {
        b.ToTable("ticket_comments");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Body).HasMaxLength(Ticket.MaxText);
        b.Property(x => x.WrittenBy).HasMaxLength(100);
    }
}

internal sealed class TicketFileConfiguration : IEntityTypeConfiguration<TicketFile>
{
    public void Configure(EntityTypeBuilder<TicketFile> b)
    {
        b.ToTable("ticket_files");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.FileName).HasMaxLength(200);
        b.Property(x => x.ContentType).HasMaxLength(100);
        b.Property(x => x.AddedBy).HasMaxLength(100);
        b.HasOne<TicketComment>().WithMany().HasForeignKey(x => x.CommentId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class TicketCategoryConfiguration : IEntityTypeConfiguration<TicketCategory>
{
    public void Configure(EntityTypeBuilder<TicketCategory> b)
    {
        b.ToTable("categories");
        b.Property(x => x.Name).HasMaxLength(100);
        b.Property(x => x.EscalateTo).HasMaxLength(100);
        b.HasIndex(x => x.Name).IsUnique();
    }
}

internal sealed class TicketStageConfiguration : IEntityTypeConfiguration<TicketStage>
{
    public void Configure(EntityTypeBuilder<TicketStage> b)
    {
        b.ToTable("stages");
        b.Ignore(x => x.Status);
        b.Property(x => x.Name).HasMaxLength(TicketStage.MaxName); // the whole list is checked: a swap of two names would break an index
        b.Property(x => x.Kind).HasConversion<string>().HasMaxLength(20);
    }
}

internal sealed class SeverityLevelConfiguration : IEntityTypeConfiguration<SeverityLevel>
{
    public void Configure(EntityTypeBuilder<SeverityLevel> b)
    {
        b.ToTable("severity_levels", t => t.HasCheckConstraint("ck_severity_levels_hours", "answer_hours >= 1 AND resolve_hours >= answer_hours"));
        b.Property(x => x.Severity).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Meaning).HasMaxLength(300);
        b.HasIndex(x => x.Severity).IsUnique();
    }
}

internal sealed class WorkingDayConfiguration : IEntityTypeConfiguration<WorkingDay>
{
    public void Configure(EntityTypeBuilder<WorkingDay> b)
    {
        b.ToTable("working_days", t => t.HasCheckConstraint("ck_working_days_times", "(from_time IS NULL AND to_time IS NULL) OR from_time < to_time"));
        b.Property(x => x.Day).HasConversion<string>().HasMaxLength(10);
        b.HasIndex(x => x.Day).IsUnique();
    }
}

internal sealed class ClosedDayConfiguration : IEntityTypeConfiguration<ClosedDay>
{
    public void Configure(EntityTypeBuilder<ClosedDay> b)
    {
        b.ToTable("closed_days");
        b.Property(x => x.Name).HasMaxLength(100);
        b.HasIndex(x => x.Date); // not unique: a renamed day is a delete and an insert in one save
    }
}
