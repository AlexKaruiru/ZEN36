using Microsoft.EntityFrameworkCore;
using Npgsql;
using Zen36.Modules.Procurement.Application.Interfaces;
using Zen36.Modules.Procurement.Domain;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Procurement.Infrastructure.Repositories.Ef;

internal sealed class EfProcRepository(ProcurementDbContext db) : IProcRepository
{
    public async Task<IReadOnlyList<PurchaseOrder>> ListOrdersAsync(string? supplierCode, OrderState? state, CancellationToken cancellationToken) =>
        await db.Orders.AsNoTracking().Include(o => o.Lines)
            .Where(o => (supplierCode == null || o.SupplierCode == supplierCode) && (state == null || o.State == state))
            .OrderByDescending(o => o.Number).Take(500).ToListAsync(cancellationToken);

    public Task<PurchaseOrder?> GetOrderAsync(Guid id, bool track, CancellationToken cancellationToken)
    {
        var query = db.Orders.Include(o => o.Lines).Where(o => o.Id == id);
        return (track ? query : query.AsNoTracking()).FirstOrDefaultAsync(cancellationToken);
    }

    public void Add(PurchaseOrder order) => db.Orders.Add(order);

    public async Task<IReadOnlyList<GoodsReceipt>> ListReceiptsAsync(Guid? orderId, CancellationToken cancellationToken) =>
        await db.Receipts.AsNoTracking().Include(r => r.Lines).ThenInclude(l => l.Batches).Where(r => orderId == null || r.OrderId == orderId)
            .OrderByDescending(r => r.Number).Take(500).ToListAsync(cancellationToken);

    public Task<GoodsReceipt?> GetReceiptAsync(Guid id, bool track, CancellationToken cancellationToken)
    {
        var query = db.Receipts.Include(r => r.Lines).ThenInclude(l => l.Batches).Where(r => r.Id == id);
        return (track ? query : query.AsNoTracking()).FirstOrDefaultAsync(cancellationToken);
    }

    public Task<bool> AnyOpenReceiptAsync(Guid orderId, CancellationToken cancellationToken) =>
        db.Receipts.AnyAsync(r => r.OrderId == orderId && r.Status != ApprovalStatus.Rejected && r.PostedAt == null, cancellationToken);

    public void Add(GoodsReceipt receipt) => db.Receipts.Add(receipt);

    public async Task<IReadOnlyList<SupplierInvoice>> ListInvoicesAsync(Guid? orderId, CancellationToken cancellationToken) =>
        await db.Invoices.AsNoTracking().Include(i => i.Lines).Where(i => orderId == null || i.OrderId == orderId)
            .OrderByDescending(i => i.Number).Take(500).ToListAsync(cancellationToken);

    public Task<SupplierInvoice?> GetInvoiceAsync(Guid id, CancellationToken cancellationToken) =>
        db.Invoices.AsNoTracking().Include(i => i.Lines).FirstOrDefaultAsync(i => i.Id == id, cancellationToken);

    public void Add(SupplierInvoice invoice) => db.Invoices.Add(invoice);
}

internal sealed class EfPurchaseReturnRepository(ProcurementDbContext db) : IPurchaseReturnRepository
{
    public async Task<IReadOnlyList<PurchaseReturn>> ListAsync(Guid? orderId, CancellationToken cancellationToken) =>
        await db.Returns.AsNoTracking().Include(r => r.Lines).Where(r => orderId == null || r.OrderId == orderId)
            .OrderByDescending(r => r.Number).Take(500).ToListAsync(cancellationToken);

    public Task<PurchaseReturn?> GetAsync(Guid id, bool track, CancellationToken cancellationToken)
    {
        var query = db.Returns.Include(r => r.Lines).Where(r => r.Id == id);
        return (track ? query : query.AsNoTracking()).FirstOrDefaultAsync(cancellationToken);
    }

    public void Add(PurchaseReturn purchaseReturn) => db.Returns.Add(purchaseReturn);
}

internal sealed class EfLandedCostRepository(ProcurementDbContext db) : ILandedCostRepository
{
    public async Task<IReadOnlyList<LandedCost>> ListAsync(CancellationToken cancellationToken) =>
        await All.AsNoTracking().OrderByDescending(c => c.Number).Take(500).ToListAsync(cancellationToken);

    public Task<LandedCost?> GetAsync(Guid id, bool track, CancellationToken cancellationToken)
    {
        var query = All.Where(c => c.Id == id);
        return (track ? query : query.AsNoTracking()).FirstOrDefaultAsync(cancellationToken);
    }

    public void Add(LandedCost landedCost) => db.LandedCosts.Add(landedCost);

    private IQueryable<LandedCost> All => db.LandedCosts.Include(c => c.Receipts).Include(c => c.Costs).Include(c => c.Items).AsSplitQuery();
}

internal sealed class EfShipmentRepository(ProcurementDbContext db) : IShipmentRepository
{
    public async Task<IReadOnlyList<Shipment>> ListAsync(CancellationToken cancellationToken) =>
        await All.AsNoTracking().OrderByDescending(s => s.Number).Take(500).ToListAsync(cancellationToken);

    public Task<Shipment?> GetAsync(Guid id, bool track, CancellationToken cancellationToken)
    {
        var query = All.Where(s => s.Id == id);
        return (track ? query : query.AsNoTracking()).FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<GoodsReceipt>> ListReceiptsAsync(Guid id, CancellationToken cancellationToken) =>
        await db.Receipts.AsNoTracking().Include(r => r.Lines).Where(r => r.ShipmentId == id && r.Status != ApprovalStatus.Rejected)
            .OrderBy(r => r.Number).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<LandedCost>> ListLandedCostsAsync(Guid id, CancellationToken cancellationToken) =>
        await db.LandedCosts.AsNoTracking().Include(c => c.Items)
            .Where(c => c.Status != ApprovalStatus.Rejected && c.Receipts.Any(x => db.Receipts.Any(r => r.Id == x.ReceiptId && r.ShipmentId == id)))
            .OrderBy(c => c.Number).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Shipment>> ListDueAsync(DateOnly to, CancellationToken cancellationToken) =>
        await db.Shipments.AsNoTracking().Where(s => s.ClosedAt == null && s.ClearedOn == null && s.FreeUntil <= to)
            .OrderBy(s => s.FreeUntil).Take(500).ToListAsync(cancellationToken);

    public void Add(Shipment shipment) => db.Shipments.Add(shipment);

    private IQueryable<Shipment> All => db.Shipments.Include(s => s.Orders).Include(s => s.Papers).Include(s => s.Costs).AsSplitQuery();
}

internal sealed class EfProcUnitOfWork(ProcurementDbContext db) : IProcUnitOfWork
{
    public Task SaveChangesAsync(CancellationToken cancellationToken) => db.SaveChangesAsync(cancellationToken);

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
            INSERT INTO proc.document_counters (series, last_number) VALUES ({series}, 1)
            ON CONFLICT (series) DO UPDATE SET last_number = proc.document_counters.last_number + 1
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
        var sql = "SELECT 1 FROM " + ProcurementDbContext.SchemaName + "." + table + " WHERE id = ANY(@ids) ORDER BY id FOR UPDATE";
        await db.Database.ExecuteSqlRawAsync(sql, [new NpgsqlParameter("ids", ids.ToArray())], cancellationToken);
    }
}
