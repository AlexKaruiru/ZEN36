using Microsoft.EntityFrameworkCore;
using Npgsql;
using Zen36.Modules.Inventory.Application.Dtos;
using Zen36.Modules.Inventory.Application.Interfaces;
using Zen36.Modules.Inventory.Domain;
using Zen36.SharedKernel;

namespace Zen36.Modules.Inventory.Infrastructure.Repositories.Ef;

internal sealed class EfWarehouseRepository(InventoryDbContext db) : IWarehouseRepository
{
    public async Task<IReadOnlyList<Warehouse>> ListAsync(CancellationToken cancellationToken) =>
        await db.Warehouses.AsNoTracking().OrderBy(w => w.Code).ToListAsync(cancellationToken);

    public Task<Warehouse?> GetAsync(string code, bool track, CancellationToken cancellationToken)
    {
        var query = db.Warehouses.Where(w => w.Code == code);
        return (track ? query : query.AsNoTracking()).FirstOrDefaultAsync(cancellationToken);
    }

    public Task<bool> HasStockAsync(Guid warehouseId, CancellationToken cancellationToken) =>
        db.Balances.AnyAsync(b => b.WarehouseId == warehouseId && b.Quantity != 0, cancellationToken);

    public void Add(Warehouse warehouse) => db.Warehouses.Add(warehouse);
}

internal sealed class EfItemRepository(InventoryDbContext db) : IItemRepository
{
    public async Task<IReadOnlyList<Item>> ListAsync(bool includeInactive, CancellationToken cancellationToken) =>
        await Full.AsNoTracking().Where(i => includeInactive || i.IsActive).OrderBy(i => i.Code).ToListAsync(cancellationToken);

    public Task<Item?> GetAsync(string code, bool track, CancellationToken cancellationToken)
    {
        var query = Full.Where(i => i.Code == code);
        return (track ? query : query.AsNoTracking()).FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Item>> GetByCodesAsync(IReadOnlyCollection<string> codes, CancellationToken cancellationToken) =>
        await Full.AsNoTracking().Where(i => codes.Contains(i.Code)).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Item>> GetManyAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) =>
        await db.Items.AsNoTracking().Where(i => ids.Contains(i.Id)).ToListAsync(cancellationToken);

    public Task<bool> HasStockAsync(Guid itemId, CancellationToken cancellationToken) =>
        db.Balances.AnyAsync(b => b.ItemId == itemId && b.Quantity != 0, cancellationToken);

    public void Add(Item item) => db.Items.Add(item);

    public async Task<TakenCode?> FindTakenAsync(Guid itemId, IReadOnlyCollection<string> codes, CancellationToken cancellationToken) =>
        await db.Items.Where(i => i.Id != itemId && codes.Contains(i.Code)).Select(i => new TakenCode(i.Code, i.Code)).FirstOrDefaultAsync(cancellationToken)
        ?? await db.Items.Where(i => i.Id != itemId).SelectMany(i => i.Barcodes.Where(b => codes.Contains(b.Code)).Select(b => new TakenCode(b.Code, i.Code)))
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<ItemGroup>> ListGroupsAsync(CancellationToken cancellationToken) =>
        await db.ItemGroups.AsNoTracking().OrderBy(g => g.Code).ToListAsync(cancellationToken);

    public Task<ItemGroup?> GetGroupAsync(string code, bool track, CancellationToken cancellationToken)
    {
        var query = db.ItemGroups.Where(g => g.Code == code);
        return (track ? query : query.AsNoTracking()).FirstOrDefaultAsync(cancellationToken);
    }

    public void Add(ItemGroup group) => db.ItemGroups.Add(group);

    private IQueryable<Item> Full => db.Items.Include(i => i.Packs).Include(i => i.Barcodes).AsSplitQuery();
}

internal sealed class EfStockRepository(InventoryDbContext db) : IStockRepository
{
    public async Task<IReadOnlyList<StockDocument>> ListDocumentsAsync(StockDocumentKind? kind, CancellationToken cancellationToken) =>
        await db.Documents.AsNoTracking().Include(d => d.Lines)
            .Where(d => kind == null || d.Kind == kind).OrderByDescending(d => d.Date).ThenByDescending(d => d.Number).Take(500)
            .ToListAsync(cancellationToken);

    public Task<StockDocument?> GetDocumentAsync(Guid id, bool track, CancellationToken cancellationToken)
    {
        var query = db.Documents.Include(d => d.Lines).Where(d => d.Id == id);
        return (track ? query : query.AsNoTracking()).FirstOrDefaultAsync(cancellationToken);
    }

    public void Add(StockDocument document) => db.Documents.Add(document);

    public Task<StockDocument?> FindBySourceKeyAsync(string sourceKey, CancellationToken cancellationToken) =>
        db.Documents.AsNoTracking().FirstOrDefaultAsync(d => d.SourceKey == sourceKey, cancellationToken);

    public async Task<IReadOnlyList<StockBalance>> GetBalancesAsync(IReadOnlyCollection<Guid> itemIds, IReadOnlyCollection<Guid> warehouseIds, CancellationToken cancellationToken) =>
        await db.Balances.Where(b => itemIds.Contains(b.ItemId) && warehouseIds.Contains(b.WarehouseId)).ToListAsync(cancellationToken);

    public void Add(StockBalance balance) => db.Balances.Add(balance);

    public void Add(StockMove move) => db.Moves.Add(move);
}

internal sealed class EfStockQueries(InventoryDbContext db) : IStockQueries
{
    public async Task<IReadOnlyList<StockBalanceDto>> BalancesAsync(string? itemCode, string? warehouseCode, bool includeZero, CancellationToken cancellationToken)
    {
        var rows = await (
            from b in db.Balances.AsNoTracking()
            join i in db.Items on b.ItemId equals i.Id
            join w in db.Warehouses on b.WarehouseId equals w.Id
            where (itemCode == null || i.Code == itemCode) && (warehouseCode == null || w.Code == warehouseCode) && (includeZero || b.Quantity != 0)
            orderby i.Code, w.Code
            select new { i.Code, i.Name, i.Unit, Warehouse = w.Code, b.Quantity, b.Value, b.LastMoveDate }).ToListAsync(cancellationToken);
        return rows.Select(r => new StockBalanceDto(
            r.Code, r.Name, r.Unit, r.Warehouse, r.Quantity, r.Value, r.Quantity == 0 ? 0 : decimal.Round(r.Value / r.Quantity, 6), r.LastMoveDate)).ToList();
    }

    public async Task<IReadOnlyList<StockMoveDto>> MovesAsync(Guid itemId, string? warehouseCode, DateOnly? start, DateOnly? end, CancellationToken cancellationToken) =>
        await (
            from m in db.Moves.AsNoTracking()
            join w in db.Warehouses on m.WarehouseId equals w.Id
            where m.ItemId == itemId && (warehouseCode == null || w.Code == warehouseCode) && (start == null || m.Date >= start) && (end == null || m.Date <= end)
            orderby m.Date, m.Id
            select new StockMoveDto(m.Date, m.DocumentId, m.DocumentNumber, m.Kind, w.Code, m.Quantity, m.Value, m.QuantityAfter, m.ValueAfter))
            .Take(5000).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<ReorderRowDto>> ReorderAsync(CancellationToken cancellationToken)
    {
        var rows = await (
            from i in db.Items.AsNoTracking()
            where i.IsActive && i.ReorderLevel != null
            let onHand = db.Balances.Where(b => b.ItemId == i.Id).Sum(b => (decimal?)b.Quantity) ?? 0m
            where onHand <= i.ReorderLevel
            orderby i.Code
            select new { i.Code, i.Name, i.Unit, OnHand = onHand, Level = i.ReorderLevel!.Value }).ToListAsync(cancellationToken);
        return rows.Select(r => new ReorderRowDto(r.Code, r.Name, r.Unit, r.OnHand, r.Level)).ToList();
    }
}

internal sealed class EfInvUnitOfWork(InventoryDbContext db) : IInvUnitOfWork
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
            INSERT INTO inv.document_counters (series, last_number) VALUES ({series}, 1)
            ON CONFLICT (series) DO UPDATE SET last_number = inv.document_counters.last_number + 1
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
        var sql = "SELECT 1 FROM " + InventoryDbContext.SchemaName + "." + table + " WHERE id = ANY(@ids) ORDER BY id FOR UPDATE";
        await db.Database.ExecuteSqlRawAsync(sql, [new NpgsqlParameter("ids", ids.ToArray())], cancellationToken);
    }

    public Task LockAsync(string name, CancellationToken cancellationToken) =>
        db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtext({name}))", cancellationToken);
}
