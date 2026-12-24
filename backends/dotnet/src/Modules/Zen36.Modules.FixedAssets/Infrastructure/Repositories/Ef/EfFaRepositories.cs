using Microsoft.EntityFrameworkCore;
using Npgsql;
using Zen36.Modules.FixedAssets.Application.Interfaces;
using Zen36.Modules.FixedAssets.Domain;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.FixedAssets.Infrastructure.Repositories.Ef;

internal sealed class EfAssetCategoryRepository(FixedAssetsDbContext db) : IAssetCategoryRepository
{
    public async Task<IReadOnlyList<AssetCategory>> ListAsync(CancellationToken cancellationToken) =>
        await db.Categories.AsNoTracking().OrderBy(c => c.Code).ToListAsync(cancellationToken);

    public Task<AssetCategory?> GetAsync(string code, bool track, CancellationToken cancellationToken)
    {
        var query = db.Categories.Where(c => c.Code == code);
        return (track ? query : query.AsNoTracking()).FirstOrDefaultAsync(cancellationToken);
    }

    public Task<bool> CodeExistsAsync(string code, CancellationToken cancellationToken) => db.Categories.AnyAsync(c => c.Code == code, cancellationToken);

    public void Add(AssetCategory category) => db.Categories.Add(category);
}

internal sealed class EfFixedAssetRepository(FixedAssetsDbContext db) : IFixedAssetRepository
{
    public async Task<IReadOnlyList<FixedAsset>> ListAsync(string? categoryCode, bool includeDisposed, CancellationToken cancellationToken)
    {
        var query = db.Assets.AsNoTracking();
        if (categoryCode is not null)
        {
            query = query.Where(a => a.CategoryCode == categoryCode);
        }

        if (!includeDisposed)
        {
            query = query.Where(a => a.DisposedOn == null);
        }

        return await query.OrderBy(a => a.Number).ToListAsync(cancellationToken);
    }

    public Task<FixedAsset?> GetAsync(Guid id, bool track, CancellationToken cancellationToken)
    {
        var query = db.Assets.Where(a => a.Id == id);
        return (track ? query : query.AsNoTracking()).FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<FixedAsset>> GetManyAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) =>
        await db.Assets.Where(a => ids.Contains(a.Id)).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<FixedAsset>> ListInServiceAsync(DateOnly month, CancellationToken cancellationToken) =>
        await db.Assets.AsNoTracking()
            .Where(a => a.JournalId != null && a.DisposedOn == null && a.DepreciationStartMonth <= month)
            .ToListAsync(cancellationToken);

    public void Add(FixedAsset asset) => db.Assets.Add(asset);
}

internal sealed class EfDepreciationRunRepository(FixedAssetsDbContext db) : IDepreciationRunRepository
{
    public async Task<IReadOnlyList<DepreciationRun>> ListAsync(CancellationToken cancellationToken) =>
        await db.DepreciationRuns.AsNoTracking().OrderByDescending(r => r.Month).ThenByDescending(r => r.CreatedAt).Take(120).ToListAsync(cancellationToken);

    public Task<DepreciationRun?> GetAsync(Guid id, bool track, CancellationToken cancellationToken)
    {
        var query = db.DepreciationRuns.Include(r => r.Lines).Where(r => r.Id == id);
        return (track ? query : query.AsNoTracking()).FirstOrDefaultAsync(cancellationToken);
    }

    public Task<DepreciationRun?> LatestAsync(CancellationToken cancellationToken) =>
        db.DepreciationRuns.AsNoTracking().Where(r => r.Status != ApprovalStatus.Rejected).OrderByDescending(r => r.Month).FirstOrDefaultAsync(cancellationToken);

    public Task<bool> AnyOpenAsync(CancellationToken cancellationToken) =>
        db.DepreciationRuns.AnyAsync(r => r.Status != ApprovalStatus.Rejected && r.JournalId == null, cancellationToken);

    public void Add(DepreciationRun run) => db.DepreciationRuns.Add(run);
}

internal sealed class EfAssetDisposalRepository(FixedAssetsDbContext db) : IAssetDisposalRepository
{
    public async Task<IReadOnlyList<AssetDisposal>> ListAsync(CancellationToken cancellationToken) =>
        await db.Disposals.AsNoTracking().OrderByDescending(d => d.Number).Take(1000).ToListAsync(cancellationToken);

    public Task<AssetDisposal?> GetAsync(Guid id, bool track, CancellationToken cancellationToken)
    {
        var query = db.Disposals.Where(d => d.Id == id);
        return (track ? query : query.AsNoTracking()).FirstOrDefaultAsync(cancellationToken);
    }

    public Task<bool> AnyOpenAsync(Guid? assetId, CancellationToken cancellationToken) =>
        db.Disposals.AnyAsync(d => d.Status != ApprovalStatus.Rejected && d.JournalId == null && (assetId == null || d.AssetId == assetId), cancellationToken);

    public void Add(AssetDisposal disposal) => db.Disposals.Add(disposal);
}

internal sealed class EfAssetAdjustmentRepository(FixedAssetsDbContext db) : IAssetAdjustmentRepository
{
    public async Task<IReadOnlyList<AssetAdjustment>> ListAsync(Guid? assetId, CancellationToken cancellationToken) =>
        await db.Adjustments.AsNoTracking().Where(a => assetId == null || a.AssetId == assetId).OrderByDescending(a => a.Number).Take(1000).ToListAsync(cancellationToken);

    public Task<AssetAdjustment?> GetAsync(Guid id, bool track, CancellationToken cancellationToken)
    {
        var query = db.Adjustments.Where(a => a.Id == id);
        return (track ? query : query.AsNoTracking()).FirstOrDefaultAsync(cancellationToken);
    }

    public Task<bool> AnyOpenAsync(Guid? assetId, CancellationToken cancellationToken) =>
        db.Adjustments.AnyAsync(a => a.Status != ApprovalStatus.Rejected && a.JournalId == null && (assetId == null || a.AssetId == assetId), cancellationToken);

    public void Add(AssetAdjustment adjustment) => db.Adjustments.Add(adjustment);
}

internal sealed class EfAssetTransferRepository(FixedAssetsDbContext db) : IAssetTransferRepository
{
    public async Task<IReadOnlyList<AssetTransfer>> ListAsync(Guid assetId, CancellationToken cancellationToken) =>
        await db.Transfers.AsNoTracking().Where(t => t.AssetId == assetId).OrderBy(t => t.Date).ThenBy(t => t.Id).ToListAsync(cancellationToken);

    public void Add(AssetTransfer transfer) => db.Transfers.Add(transfer);
}

internal sealed class EfFaDocumentNumbers(FixedAssetsDbContext db) : IFaDocumentNumbers
{
    public async Task<long> NextAsync(string series, CancellationToken cancellationToken)
    {
        // Row lock held until the surrounding transaction ends: gap-free, never repeated.
        var numbers = await db.Database.SqlQuery<long>($"""
            INSERT INTO fa.document_counters (series, last_number) VALUES ({series}, 1)
            ON CONFLICT (series) DO UPDATE SET last_number = fa.document_counters.last_number + 1
            RETURNING last_number AS "Value"
            """).ToListAsync(cancellationToken);
        return numbers.Single();
    }
}

internal sealed class EfFaUnitOfWork(FixedAssetsDbContext db) : IFaUnitOfWork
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

    public async Task LockAsync<TEntity>(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
        where TEntity : class
    {
        if (ids.Count == 0)
        {
            return;
        }

        // Table name comes from the EF model (never from input); ids are a parameter.
        var table = db.Model.FindEntityType(typeof(TEntity))!.GetTableName();
        var sql = "SELECT 1 FROM " + FixedAssetsDbContext.SchemaName + "." + table + " WHERE id = ANY(@ids) ORDER BY id FOR UPDATE";
        await db.Database.ExecuteSqlRawAsync(sql, [new NpgsqlParameter("ids", ids.ToArray())], cancellationToken);
    }

    public Task LockAsync(string name, CancellationToken cancellationToken) =>
        db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtext({name}))", cancellationToken);
}
