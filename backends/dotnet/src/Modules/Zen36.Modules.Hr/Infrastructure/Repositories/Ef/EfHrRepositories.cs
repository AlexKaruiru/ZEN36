using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Zen36.Modules.Hr.Application.Interfaces;
using Zen36.Modules.Hr.Domain;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Hr.Infrastructure.Repositories.Ef;

internal sealed class EfHrRepository(HrDbContext db) : IHrRepository
{
    public async Task<IReadOnlyList<Employee>> ListEmployeesAsync(CancellationToken cancellationToken) =>
        await db.Employees.AsNoTracking().Include(e => e.PayItems).OrderBy(e => e.Code).ToListAsync(cancellationToken);

    public Task<Employee?> GetEmployeeAsync(string code, bool track, CancellationToken cancellationToken)
    {
        var query = db.Employees.Include(e => e.PayItems).Where(e => e.Code == code);
        return (track ? query : query.AsNoTracking()).FirstOrDefaultAsync(cancellationToken);
    }

    public void Add(Employee employee) => db.Employees.Add(employee);

    public async Task<IReadOnlyList<PayItem>> ListPayItemsAsync(CancellationToken cancellationToken) =>
        await db.PayItems.AsNoTracking().Include(i => i.Rates).ThenInclude(r => r.Bands).OrderBy(i => i.Code).ToListAsync(cancellationToken);

    public Task<PayItem?> GetPayItemAsync(string code, bool track, CancellationToken cancellationToken)
    {
        var query = db.PayItems.Include(i => i.Rates).ThenInclude(r => r.Bands).Where(i => i.Code == code);
        return (track ? query : query.AsNoTracking()).FirstOrDefaultAsync(cancellationToken);
    }

    public void Add(PayItem item) => db.PayItems.Add(item);

    // Lists carry totals only; payslips come with a single run.
    public async Task<IReadOnlyList<PayrollRun>> ListRunsAsync(CancellationToken cancellationToken) =>
        await db.Runs.AsNoTracking().OrderByDescending(r => r.Period).ThenByDescending(r => r.Number).Take(120).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<PayrollRun>> ListRunsOfAsync(Guid employeeId, CancellationToken cancellationToken) =>
        await db.Runs.AsNoTracking().Where(r => r.Payslips.Any(p => p.EmployeeId == employeeId))
            .Include(r => r.Payslips.Where(p => p.EmployeeId == employeeId)).ThenInclude(p => p.Lines)
            .OrderByDescending(r => r.Period).ThenByDescending(r => r.Number).Take(120).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<PayrollRun>> ListRunsForAsync(DateOnly period, CancellationToken cancellationToken) =>
        await db.Runs.AsNoTracking().Include(r => r.Payslips).ThenInclude(p => p.Lines).AsSplitQuery()
            .Where(r => r.Period == period && r.Status != ApprovalStatus.Rejected).OrderBy(r => r.Number).ToListAsync(cancellationToken);

    public Task<PayrollRun?> GetRunAsync(Guid id, bool track, CancellationToken cancellationToken)
    {
        var query = db.Runs.Include(r => r.Payslips).ThenInclude(p => p.Lines).AsSplitQuery().Where(r => r.Id == id);
        return (track ? query : query.AsNoTracking()).FirstOrDefaultAsync(cancellationToken);
    }

    public Task<bool> RunExistsAsync(DateOnly period, CancellationToken cancellationToken) =>
        db.Runs.AnyAsync(r => r.Period == period && r.DepartureId == null && r.Status != ApprovalStatus.Rejected, cancellationToken);

    public void Add(PayrollRun run) => db.Runs.Add(run);
}

internal sealed class EfHrRecords(HrDbContext db) : IHrRecords
{
    public async Task<List<T>> ListAsync<T>(Expression<Func<T, bool>>? where, CancellationToken cancellationToken)
        where T : Entity
    {
        IQueryable<T> query = db.Set<T>();
        return await (where is null ? query : query.Where(where)).ToListAsync(cancellationToken);
    }

    public void Add<T>(T entity)
        where T : Entity => db.Set<T>().Add(entity);

    public void Remove<T>(T entity)
        where T : Entity => db.Set<T>().Remove(entity);

    public async Task<IReadOnlyDictionary<Guid, DateTimeOffset>> LastDeviceEventsAsync(CancellationToken cancellationToken) =>
        await db.Set<ClockEvent>().Where(e => e.DeviceId != null).GroupBy(e => e.DeviceId!.Value)
            .Select(g => new { g.Key, At = g.Max(e => e.At) }).ToDictionaryAsync(g => g.Key, g => g.At, cancellationToken);

    public async Task<DateOnly?> FirstDayKeptAsync(CancellationToken cancellationToken)
    {
        var clocked = await db.Set<ClockEvent>().Where(e => e.VoidedAt == null).MinAsync(e => (DateOnly?)e.Day, cancellationToken);
        var marked = await db.Set<AttendanceNote>().MinAsync(n => (DateOnly?)n.Day, cancellationToken);
        return clocked is null || marked < clocked ? marked : clocked;
    }
}

internal sealed class EfHrUnitOfWork(HrDbContext db) : IHrUnitOfWork
{
    public Task SaveChangesAsync(CancellationToken cancellationToken) => db.SaveChangesAsync(cancellationToken);

    public async Task<bool> TrySaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            db.ChangeTracker.Clear();
            return false;
        }
    }

    public void Forget() => db.ChangeTracker.Clear();

    public async Task<Result<T>> InTransactionAsync<T>(Func<CancellationToken, Task<Result<T>>> work, CancellationToken cancellationToken)
    {
        if (db.Database.CurrentTransaction is not null)
        {
            return await work(cancellationToken);
        }

        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var result = await work(cancellationToken);
        if (result.IsSuccess)
        {
            await tx.CommitAsync(cancellationToken);
        }
        else
        {
            await tx.RollbackAsync(cancellationToken);
        }

        return result;
    }

    public async Task<long> NextNumberAsync(string series, CancellationToken cancellationToken)
    {
        // Row lock held until the surrounding transaction ends: gap-free, never repeated.
        var numbers = await db.Database.SqlQuery<long>($"""
            INSERT INTO hr.document_counters (series, last_number) VALUES ({series}, 1)
            ON CONFLICT (series) DO UPDATE SET last_number = hr.document_counters.last_number + 1
            RETURNING last_number AS "Value"
            """).ToListAsync(cancellationToken);
        return numbers.Single();
    }

    public async Task LockAsync<TEntity>(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
        where TEntity : class
    {
        if (ids.Count == 0)
        {
            return;
        }

        // Table name comes from the EF model (never from input); ids are a parameter.
        var table = db.Model.FindEntityType(typeof(TEntity))!.GetTableName();
        var sql = "SELECT 1 FROM " + HrDbContext.SchemaName + "." + table + " WHERE id = ANY(@ids) ORDER BY id FOR UPDATE";
        await db.Database.ExecuteSqlRawAsync(sql, [new NpgsqlParameter("ids", ids.ToArray())], cancellationToken);
    }
}
