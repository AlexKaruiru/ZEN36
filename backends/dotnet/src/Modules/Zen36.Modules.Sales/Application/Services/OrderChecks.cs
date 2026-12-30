using Microsoft.Extensions.Options;
using Zen36.Modules.Inventory.Contracts;
using Zen36.Modules.Ledger.Contracts;
using Zen36.Modules.Sales.Application.Interfaces;
using Zen36.Modules.Sales.Domain;
using Zen36.SharedKernel;

namespace Zen36.Modules.Sales.Application.Services;

/// <summary>May this customer order more, and is there stock for it?</summary>
public sealed class OrderChecks(
    ISalesRepository store, IReceivablesService receivables, ITaxCodeList taxCodes, IStockOnHand stock, IClock clock, IOptionsMonitor<SalesOptions> options)
{
    /// <summary>Null when the company does not check credit.</summary>
    public async Task<CustomerStanding?> StandingAsync(SalesOrder order, CancellationToken cancellationToken)
    {
        var o = options.CurrentValue;
        if (!o.CheckCredit || await receivables.GetCreditAsync(order.CustomerCode, cancellationToken) is not { } credit)
        {
            return null;
        }

        var rates = (await taxCodes.ListUsableAsync(cancellationToken)).ToDictionary(t => t.Code, t => t.Rate, StringComparer.OrdinalIgnoreCase);
        var others = (await store.ListUnbilledOrdersAsync(order.CustomerCode, cancellationToken)).Where(x => x.Id != order.Id);
        return new CustomerStanding(
            credit.Limit, credit.Owes, others.Sum(x => x.Unbilled(rates, o.AmountDecimals)), order.Unbilled(rates, o.AmountDecimals),
            credit.Overdue, credit.OldestDueDate is { } due ? Math.Max(0, clock.Today.DayNumber - due.DayNumber) : 0, o.OverdueDaysAllowed);
    }

    /// <summary>By item, what the order still has to deliver; empty when nothing.</summary>
    public async Task<IReadOnlyList<OrderStock>> StockAsync(SalesOrder order, CancellationToken cancellationToken)
    {
        if (order.WarehouseCode is not { } warehouse || order.State != OrderState.Open)
        {
            return [];
        }

        var needed = order.Lines.Where(l => l.IsStock && l.ToDeliver > 0).GroupBy(l => l.ItemCode!).ToDictionary(g => g.Key, g => g.Sum(l => l.ToDeliver));
        if (needed.Count == 0)
        {
            return [];
        }

        var held = (await stock.ListAsync(warehouse, cancellationToken)).ToDictionary(s => s.ItemCode, s => s.Quantity);
        var reserved = (options.CurrentValue.ReserveStock ? await store.ListPromisedAsync(cancellationToken) : [])
            .Where(p => p.WarehouseCode == warehouse && p.OrderId != order.Id && order.ComesAfter(p.ApprovedAt, p.OrderNumber))
            .GroupBy(p => p.ItemCode).ToDictionary(g => g.Key, g => g.Sum(p => p.Quantity));
        return needed.OrderBy(n => n.Key, StringComparer.Ordinal)
            .Select(n => new OrderStock(n.Key, n.Value, held.GetValueOrDefault(n.Key), reserved.GetValueOrDefault(n.Key))).ToList();
    }

    /// <summary>Why this delivery would take stock that was promised to orders approved earlier; null when it does not. Too little stock altogether is for Inventory to refuse.</summary>
    public async Task<string?> PromisedToOthersAsync(SalesOrder order, Delivery delivery, CancellationToken cancellationToken)
    {
        if (!options.CurrentValue.ReserveStock)
        {
            return null;
        }

        var items = (await StockAsync(order, cancellationToken)).ToDictionary(s => s.ItemCode);
        foreach (var line in delivery.Lines.Where(l => l.ItemCode is not null).GroupBy(l => l.ItemCode!))
        {
            var wanted = line.Sum(l => l.Quantity);
            if (items.GetValueOrDefault(line.Key) is { Reserved: > 0 } s && wanted > s.Free && wanted <= s.OnHand)
            {
                return FormattableString.Invariant($"{s.ItemCode}: {s.OnHand:0.####} in stock, but {s.Reserved:0.####} is reserved for orders approved earlier.");
            }
        }

        return null;
    }
}

/// <summary>Tells Inventory what approved orders have reserved. Apart from <see cref="OrderChecks"/>, which itself asks Inventory: together they would wait for each other.</summary>
public sealed class OrderReservations(ISalesRepository store, IOptionsMonitor<SalesOptions> options) : IStockReservations
{
    public async Task<IReadOnlyList<ReservedStock>> ListAsync(CancellationToken cancellationToken) =>
        options.CurrentValue.ReserveStock
            ? (await store.ListPromisedAsync(cancellationToken)).Select(p => new ReservedStock(p.ItemCode, p.WarehouseCode, p.Quantity)).ToList()
            : [];
}
