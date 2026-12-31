using Microsoft.Extensions.Options;
using Zen36.Modules.Procurement.Application.Dtos;
using Zen36.Modules.Procurement.Application.Interfaces;
using Zen36.Modules.Procurement.Domain;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;
using Zen36.SharedKernel.Notifications;

namespace Zen36.Modules.Procurement.Application.Services;

/// <summary>The files of goods from abroad.</summary>
// Not yet: scans of the papers on the file, duty worked out from the tariff code, containers with their own dates, tracking from the carrier.
public sealed class ShipmentService(
    IShipmentRepository store, IProcRepository purchasing, IPurchaseReturnRepository returns, IProcUnitOfWork unitOfWork, ICurrentUser currentUser, IClock clock, IOptionsMonitor<ProcurementOptions> options) : IShipmentService
{
    public async Task<IReadOnlyList<ShipmentSummaryDto>> ListAsync(CancellationToken cancellationToken) =>
        (await store.ListAsync(cancellationToken)).Select(s => s.ToSummary(clock.Today)).ToList();

    public async Task<Result<ShipmentDto>> GetAsync(Guid id, CancellationToken cancellationToken) =>
        await store.GetAsync(id, false, cancellationToken) is { } s ? await DtoAsync(s, cancellationToken) : ProcErrors.ShipmentNotFound(id);

    public Task<Result<ShipmentDto>> CreateAsync(SaveShipmentRequest request, CancellationToken cancellationToken) =>
        unitOfWork.InTransactionAsync<ShipmentDto>(async ct =>
        {
            var orders = await OrdersAsync(request, ct);
            if (orders.IsFailure)
            {
                return orders.Error;
            }

            var made = Shipment.Create($"SHP-{await unitOfWork.NextNumberAsync("SHP", ct):D6}", Input(request), orders.Value, options.CurrentValue.AmountDecimals);
            if (made.IsFailure)
            {
                return made.Error;
            }

            store.Add(made.Value);
            await unitOfWork.SaveChangesAsync(ct);
            return await DtoAsync(made.Value, ct);
        }, cancellationToken);

    public Task<Result<ShipmentDto>> ChangeAsync(Guid id, SaveShipmentRequest request, CancellationToken cancellationToken) =>
        WithAsync(id, async (shipment, ct) =>
        {
            // Several people keep one file: nobody undoes what another has just filled in.
            if (request.Revision is { } seen && seen != shipment.Revision)
            {
                return ProcErrors.ShipmentChanged(shipment.Number, shipment.LastChangedBy);
            }

            var orders = await OrdersAsync(request, ct);
            if (orders.IsFailure)
            {
                return orders.Error;
            }

            var received = (await store.ListReceiptsAsync(id, ct)).Select(r => r.OrderId).ToHashSet();
            return shipment.Change(Input(request), orders.Value, received, options.CurrentValue.AmountDecimals);
        }, cancellationToken);

    public Task<Result<ShipmentDto>> CloseAsync(Guid id, CancellationToken cancellationToken) =>
        WithAsync(id, async (shipment, ct) =>
            (await store.ListReceiptsAsync(id, ct)).Where(r => !r.IsPosted).Select(r => r.Number)
                .Concat((await store.ListLandedCostsAsync(id, ct)).Where(c => !c.IsPosted).Select(c => c.Number)).FirstOrDefault() is { } waiting
                ? ProcErrors.ShipmentUnfinished(shipment.Number, waiting)
                : shipment.Close(currentUser.UserName ?? "system", clock.UtcNow), cancellationToken);

    public Task<Result<ShipmentDto>> ReopenAsync(Guid id, CancellationToken cancellationToken) =>
        WithAsync(id, (shipment, _) => Task.FromResult(shipment.Reopen()), cancellationToken);

    private Task<Result<ShipmentDto>> WithAsync(Guid id, Func<Shipment, CancellationToken, Task<Result>> change, CancellationToken cancellationToken) =>
        unitOfWork.InTransactionAsync<ShipmentDto>(async ct =>
        {
            await unitOfWork.LockAsync<Shipment>([id], ct);
            if (await store.GetAsync(id, true, ct) is not { } shipment)
            {
                return ProcErrors.ShipmentNotFound(id);
            }

            var done = await change(shipment, ct);
            if (done.IsFailure)
            {
                return done.Error;
            }

            await unitOfWork.SaveChangesAsync(ct);
            return await DtoAsync(shipment, ct);
        }, cancellationToken);

    private async Task<ShipmentDto> DtoAsync(Shipment s, CancellationToken ct)
    {
        var receipts = await store.ListReceiptsAsync(s.Id, ct);
        var back = new List<PurchaseReturn>();
        foreach (var orderId in receipts.Select(r => r.OrderId).Distinct())
        {
            back.AddRange(await returns.ListAsync(orderId, ct));
        }

        var landed = await store.ListLandedCostsAsync(s.Id, ct);
        var weights = landed.SelectMany(c => c.Items).GroupBy(i => i.ItemCode).ToDictionary(g => g.Key, g => g.Last().UnitWeight);
        var goods = LandedCost.StockOf(receipts.Where(r => r.IsPosted).ToList(), back, weights, options.CurrentValue.AmountDecimals);
        return s.ToDto(receipts, landed, goods, clock.Today);
    }

    private async Task<Result<IReadOnlyList<PurchaseOrder>>> OrdersAsync(SaveShipmentRequest request, CancellationToken ct)
    {
        var orders = new List<PurchaseOrder>();
        foreach (var id in (request.OrderIds ?? []).Take(Shipment.MaxOrders + 1))
        {
            if (await purchasing.GetOrderAsync(id, false, ct) is not { } order)
            {
                return ProcErrors.OrderNotFound(id);
            }

            orders.Add(order);
        }

        return orders;
    }

    private static ShipmentInput Input(SaveShipmentRequest r) => new(
        r.Mode, r.Carrier, r.TransportNumber, r.Containers, r.Port, r.Agent, r.DeclarationNumber, r.EntryNumber, r.Notes,
        r.DepartedOn, r.ExpectedOn, r.ArrivedOn, r.FreeUntil, r.ClearedOn,
        (r.Papers ?? []).Select(p => new ShipmentPaperInput(p.Kind, p.Number, p.ReceivedOn)).ToList(),
        (r.Costs ?? []).Select(c => new ShipmentCostInput(c.Description, c.Amount, c.Basis)).ToList());
}

/// <summary>Shipments whose free days at the port end soon, for whoever keeps the file: storage costs money every day.</summary>
public sealed class ShipmentReminders(IShipmentRepository store) : IReminderSource
{
    private const int DaysBefore = 3;

    public async Task<IReadOnlyList<Reminder>> DueAsync(DateOnly today, CancellationToken cancellationToken) =>
        (await store.ListDueAsync(today.AddDays(DaysBefore), cancellationToken))
            .Select(s => new Reminder("proc.shipment", $"{s.Id} {s.FreeUntil:yyyyMMdd}", s.Number, s.TransportNumber ?? s.Carrier ?? s.Number, s.FreeUntil!.Value, $"/proc/shipments/{s.Id}", "proc.orders.edit", s.CreatedBy))
            .ToList();
}
