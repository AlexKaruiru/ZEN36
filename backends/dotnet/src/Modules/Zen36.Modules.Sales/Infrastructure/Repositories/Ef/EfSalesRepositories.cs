using Microsoft.EntityFrameworkCore;
using Npgsql;
using Zen36.Modules.Sales.Application.Interfaces;
using Zen36.Modules.Sales.Domain;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Sales.Infrastructure.Repositories.Ef;

internal sealed class EfSalesRepository(SalesDbContext db) : ISalesRepository
{
    public async Task<IReadOnlyList<SalesOrder>> ListOrdersAsync(string? customerCode, OrderState? state, CancellationToken cancellationToken) =>
        await db.Orders.AsNoTracking().Include(o => o.Lines)
            .Where(o => (customerCode == null || o.CustomerCode == customerCode) && (state == null || o.State == state))
            .OrderByDescending(o => o.Number).Take(500).ToListAsync(cancellationToken);

    public Task<SalesOrder?> GetOrderAsync(Guid id, bool track, CancellationToken cancellationToken)
    {
        var query = db.Orders.Include(o => o.Lines).Where(o => o.Id == id);
        return (track ? query : query.AsNoTracking()).FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<SalesOrder>> ListUnbilledOrdersAsync(string customerCode, CancellationToken cancellationToken) =>
        await db.Orders.AsNoTracking().Include(o => o.Lines)
            .Where(o => o.CustomerCode == customerCode && o.Status == ApprovalStatus.Approved
                && (o.State == OrderState.Open || (o.State == OrderState.Closed && o.Lines.Any(l => l.Delivered > l.Returned + l.Invoiced))))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<PromisedStock>> ListPromisedAsync(CancellationToken cancellationToken) =>
        (await (
            from o in db.Orders.AsNoTracking()
            from l in o.Lines
            where o.Status == ApprovalStatus.Approved && o.State == OrderState.Open && l.ItemCode != null && l.Quantity > l.Delivered
            select new { o.Id, o.Number, At = o.VerifiedAt ?? o.CreatedAt, l.ItemCode, o.WarehouseCode, Left = l.Quantity - l.Delivered }).ToListAsync(cancellationToken))
        .Select(r => new PromisedStock(r.Id, r.Number, r.At, r.ItemCode!, r.WarehouseCode!, r.Left)).ToList();

    public void Add(SalesOrder order) => db.Orders.Add(order);

    public async Task<IReadOnlyList<Delivery>> ListDeliveriesAsync(Guid? orderId, CancellationToken cancellationToken) =>
        await db.Deliveries.AsNoTracking().Include(r => r.Lines).Where(r => orderId == null || r.OrderId == orderId)
            .OrderByDescending(r => r.Number).Take(500).ToListAsync(cancellationToken);

    public Task<Delivery?> GetDeliveryAsync(Guid id, bool track, CancellationToken cancellationToken)
    {
        var query = db.Deliveries.Include(r => r.Lines).Where(r => r.Id == id);
        return (track ? query : query.AsNoTracking()).FirstOrDefaultAsync(cancellationToken);
    }

    public Task<bool> AnyOpenDeliveryAsync(Guid orderId, CancellationToken cancellationToken) =>
        db.Deliveries.AnyAsync(r => r.OrderId == orderId && r.Status != ApprovalStatus.Rejected && r.PostedAt == null, cancellationToken);

    public void Add(Delivery delivery) => db.Deliveries.Add(delivery);

    public async Task<IReadOnlyList<SalesInvoice>> ListInvoicesAsync(Guid? orderId, CancellationToken cancellationToken) =>
        await db.Invoices.AsNoTracking().Include(i => i.Lines).Where(i => orderId == null || i.OrderId == orderId)
            .OrderByDescending(i => i.Number).Take(500).ToListAsync(cancellationToken);

    public Task<SalesInvoice?> GetInvoiceAsync(Guid id, CancellationToken cancellationToken) =>
        db.Invoices.AsNoTracking().Include(i => i.Lines).FirstOrDefaultAsync(i => i.Id == id, cancellationToken);

    public void Add(SalesInvoice invoice) => db.Invoices.Add(invoice);
}

internal sealed class EfSalesReturnRepository(SalesDbContext db) : ISalesReturnRepository
{
    public async Task<IReadOnlyList<SalesReturn>> ListAsync(Guid? orderId, CancellationToken cancellationToken) =>
        await db.Returns.AsNoTracking().Include(r => r.Lines).Where(r => orderId == null || r.OrderId == orderId)
            .OrderByDescending(r => r.Number).Take(500).ToListAsync(cancellationToken);

    public Task<SalesReturn?> GetAsync(Guid id, bool track, CancellationToken cancellationToken)
    {
        var query = db.Returns.Include(r => r.Lines).Where(r => r.Id == id);
        return (track ? query : query.AsNoTracking()).FirstOrDefaultAsync(cancellationToken);
    }

    public void Add(SalesReturn salesReturn) => db.Returns.Add(salesReturn);
}

internal sealed class EfSalesUnitOfWork(SalesDbContext db) : ISalesUnitOfWork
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
            INSERT INTO sales.document_counters (series, last_number) VALUES ({series}, 1)
            ON CONFLICT (series) DO UPDATE SET last_number = sales.document_counters.last_number + 1
            RETURNING last_number AS "Value"
            """).ToListAsync(cancellationToken);
        return numbers.Single();
    }

    public Task LockAsync(string name, CancellationToken cancellationToken) =>
        db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtext({name}))", cancellationToken);

    public async Task LockAsync<TEntity>(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
        where TEntity : class
    {
        if (ids.Count == 0)
        {
            return;
        }

        // Table name comes from the EF model (never from input); ids are a parameter.
        var table = db.Model.FindEntityType(typeof(TEntity))!.GetTableName();
        var sql = "SELECT 1 FROM " + SalesDbContext.SchemaName + "." + table + " WHERE id = ANY(@ids) ORDER BY id FOR UPDATE";
        await db.Database.ExecuteSqlRawAsync(sql, [new NpgsqlParameter("ids", ids.ToArray())], cancellationToken);
    }
}
