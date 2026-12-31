using Microsoft.EntityFrameworkCore;
using Npgsql;
using Zen36.Modules.Pos.Application.Interfaces;
using Zen36.Modules.Pos.Domain;
using Zen36.SharedKernel;

namespace Zen36.Modules.Pos.Infrastructure.Repositories.Ef;

internal sealed class EfPosRepository(PosDbContext db) : IPosRepository
{
    public async Task<IReadOnlyList<PaymentMethod>> ListMethodsAsync(CancellationToken cancellationToken) =>
        await db.PaymentMethods.AsNoTracking().OrderBy(m => m.Code).ToListAsync(cancellationToken);

    /// <summary>Tracked: activate/deactivate changes it.</summary>
    public Task<PaymentMethod?> GetMethodAsync(string code, CancellationToken cancellationToken) => db.PaymentMethods.FirstOrDefaultAsync(m => m.Code == code, cancellationToken);

    public void Add(PaymentMethod method) => db.PaymentMethods.Add(method);

    public async Task<IReadOnlyList<Till>> ListTillsAsync(CancellationToken cancellationToken) => await db.Tills.AsNoTracking().OrderBy(t => t.Code).ToListAsync(cancellationToken);

    public Task<Till?> GetTillAsync(string code, CancellationToken cancellationToken) => db.Tills.FirstOrDefaultAsync(t => t.Code == code, cancellationToken);

    public void Add(Till till) => db.Tills.Add(till);

    public async Task<IReadOnlyList<Shift>> ListShiftsAsync(string? tillCode, bool openOnly, string? cashier, CancellationToken cancellationToken) =>
        await db.Shifts.AsNoTracking()
            .Where(s => (tillCode == null || s.TillCode == tillCode) && (!openOnly || s.Status == ShiftStatus.Open) && (cashier == null || s.Cashier.ToLower() == cashier.ToLower()))
            .OrderByDescending(s => s.Number).Take(500).ToListAsync(cancellationToken);

    public Task<Shift?> GetShiftAsync(Guid id, bool track, CancellationToken cancellationToken)
    {
        var query = db.Shifts.Where(s => s.Id == id);
        return (track ? query : query.AsNoTracking()).FirstOrDefaultAsync(cancellationToken);
    }

    public Task<Shift?> GetOpenShiftAsync(Guid tillId, CancellationToken cancellationToken) =>
        db.Shifts.AsNoTracking().FirstOrDefaultAsync(s => s.TillId == tillId && s.Status == ShiftStatus.Open, cancellationToken);

    public void Add(Shift shift) => db.Shifts.Add(shift);

    public async Task<IReadOnlyList<PosSale>> ListSalesAsync(Guid shiftId, CancellationToken cancellationToken) =>
        await db.Sales.AsNoTracking().Include(s => s.Lines).Include(s => s.Payments).AsSplitQuery()
            .Where(s => s.ShiftId == shiftId).OrderBy(s => s.Number).ToListAsync(cancellationToken);

    public Task<PosSale?> GetSaleAsync(Guid id, bool track, CancellationToken cancellationToken)
    {
        var query = db.Sales.Include(s => s.Lines).Include(s => s.Payments).AsSplitQuery().Where(s => s.Id == id);
        return (track ? query : query.AsNoTracking()).FirstOrDefaultAsync(cancellationToken);
    }

    public Task<PosSale?> FindSaleAsync(string clientReference, CancellationToken cancellationToken) =>
        db.Sales.AsNoTracking().Include(s => s.Lines).Include(s => s.Payments).AsSplitQuery().FirstOrDefaultAsync(s => s.ClientReference == clientReference, cancellationToken);

    public void Add(PosSale sale) => db.Sales.Add(sale);

    public async Task<IReadOnlyList<HeldSale>> ListHeldAsync(string warehouseCode, CancellationToken cancellationToken) =>
        await db.HeldSales.AsNoTracking().Include(h => h.Lines).Where(h => h.WarehouseCode == warehouseCode && h.Status == HeldSaleStatus.Held)
            .OrderBy(h => h.CreatedAt).ToListAsync(cancellationToken);

    /// <summary>Tracked: recalling or discarding changes it.</summary>
    public Task<HeldSale?> GetHeldAsync(Guid id, CancellationToken cancellationToken) =>
        db.HeldSales.Include(h => h.Lines).FirstOrDefaultAsync(h => h.Id == id, cancellationToken);

    public Task<HeldSale?> FindHeldAsync(string clientReference, CancellationToken cancellationToken) =>
        db.HeldSales.AsNoTracking().Include(h => h.Lines).FirstOrDefaultAsync(h => h.ClientReference == clientReference, cancellationToken);

    public void Add(HeldSale held) => db.HeldSales.Add(held);

    public async Task<IReadOnlyList<CashReason>> ListCashReasonsAsync(CancellationToken cancellationToken) =>
        await db.CashReasons.AsNoTracking().OrderBy(r => r.Code).ToListAsync(cancellationToken);

    /// <summary>Tracked: activate/deactivate changes it.</summary>
    public Task<CashReason?> GetCashReasonAsync(string code, CancellationToken cancellationToken) => db.CashReasons.FirstOrDefaultAsync(r => r.Code == code, cancellationToken);

    public void Add(CashReason reason) => db.CashReasons.Add(reason);

    public async Task<IReadOnlyList<CashMovement>> ListCashMovementsAsync(Guid shiftId, CancellationToken cancellationToken) =>
        await db.CashMovements.AsNoTracking().Where(m => m.ShiftId == shiftId).OrderBy(m => m.CreatedAt).ToListAsync(cancellationToken);

    /// <summary>Tracked: voiding changes it.</summary>
    public Task<CashMovement?> GetCashMovementAsync(Guid id, CancellationToken cancellationToken) => db.CashMovements.FirstOrDefaultAsync(m => m.Id == id, cancellationToken);

    public void Add(CashMovement movement) => db.CashMovements.Add(movement);

    public async Task<IReadOnlyDictionary<string, decimal>> SoldNotIssuedAsync(string warehouseCode, CancellationToken cancellationToken) =>
        await (
            from l in db.Set<PosSaleLine>()
            join s in db.Sales on l.SaleId equals s.Id
            join sh in db.Shifts on s.ShiftId equals sh.Id
            join t in db.Tills on sh.TillId equals t.Id
            where t.WarehouseCode == warehouseCode && !sh.Posted && sh.StockIssueNumber == null && s.Status == SaleStatus.Completed
            group l.Quantity * l.PackSize by l.ItemCode)
            .ToDictionaryAsync(g => g.Key, g => g.Sum(), cancellationToken);

    public async Task<IReadOnlyList<LastPrice>> LastPricesAsync(DateTimeOffset since, CancellationToken cancellationToken) =>
        await (
            from l in db.Set<PosSaleLine>()
            join s in db.Sales on l.SaleId equals s.Id
            where s.SoldAt >= since && s.Status == SaleStatus.Completed && l.UnitPrice > 0 && l.Pack == null
            group new { l.ItemCode, l.UnitPrice, l.TaxCode, l.LineNo, s.SoldAt } by l.ItemCode into g
            select g.OrderByDescending(x => x.SoldAt).ThenByDescending(x => x.LineNo).Select(x => new LastPrice(x.ItemCode, x.UnitPrice, x.TaxCode)).First())
            .ToListAsync(cancellationToken);
}

internal sealed class EfPosUnitOfWork(PosDbContext db) : IPosUnitOfWork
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

    public async Task<long> NextNumberAsync(string series, CancellationToken cancellationToken)
    {
        // Row lock held until the surrounding transaction ends: gap-free, never repeated.
        var numbers = await db.Database.SqlQuery<long>($"""
            INSERT INTO pos.document_counters (series, last_number) VALUES ({series}, 1)
            ON CONFLICT (series) DO UPDATE SET last_number = pos.document_counters.last_number + 1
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
        var sql = "SELECT 1 FROM " + PosDbContext.SchemaName + "." + table + " WHERE id = ANY(@ids) ORDER BY id FOR UPDATE";
        await db.Database.ExecuteSqlRawAsync(sql, [new NpgsqlParameter("ids", ids.ToArray())], cancellationToken);
    }
}
