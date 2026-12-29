using Microsoft.EntityFrameworkCore;
using Npgsql;
using Zen36.Infrastructure.Common.Persistence;
using Zen36.Modules.Education.Application;
using Zen36.SharedKernel;

namespace Zen36.Modules.Education.Infrastructure;

public sealed class EducationDbContext(DbContextOptions<EducationDbContext> options) : ModuleDbContext(options)
{
    public const string SchemaName = "edu";

    protected override string Schema => SchemaName;

    protected override void ConfigureModel(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(EducationDbContext).Assembly);
}

/// <summary>Lets `dotnet ef` (zen.ps1 migration / model-sql) build the context without a database or the Host.</summary>
public sealed class EducationDesignTimeFactory : Microsoft.EntityFrameworkCore.Design.IDesignTimeDbContextFactory<EducationDbContext>
{
    public EducationDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<EducationDbContext>();
        ModuleDbContextExtensions.Configure(options, "Host=localhost;Database=zen36_design");
        return new EducationDbContext(options.Options);
    }
}

internal sealed class EfEducationRepository(EducationDbContext db) : IEducationRepository
{
    public async Task<List<T>> ListAsync<T>(System.Linq.Expressions.Expression<Func<T, bool>>? where, CancellationToken cancellationToken)
        where T : Entity
    {
        IQueryable<T> query = db.Set<T>();
        return await (where is null ? query : query.Where(where)).ToListAsync(cancellationToken);
    }

    public void Add<T>(T entity)
        where T : Entity => db.Set<T>().Add(entity);

    public void Remove<T>(T entity)
        where T : Entity => db.Set<T>().Remove(entity);
}

internal sealed class EfEducationUnitOfWork(EducationDbContext db) : IEducationUnitOfWork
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
}
