using Zen36.Modules.Procurement.Application.Dtos;
using Zen36.Modules.Procurement.Domain;
using Zen36.SharedKernel;

namespace Zen36.Modules.Procurement.Application.Interfaces;

public interface IShipmentRepository
{
    Task<IReadOnlyList<Shipment>> ListAsync(CancellationToken cancellationToken);

    Task<Shipment?> GetAsync(Guid id, bool track, CancellationToken cancellationToken);

    /// <summary>Goods received from it, not the rejected ones; by number.</summary>
    Task<IReadOnlyList<GoodsReceipt>> ListReceiptsAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Costs added to those receipts, not the rejected ones; by number.</summary>
    Task<IReadOnlyList<LandedCost>> ListLandedCostsAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Not cleared, and their free days end by then or have ended.</summary>
    Task<IReadOnlyList<Shipment>> ListDueAsync(DateOnly to, CancellationToken cancellationToken);

    void Add(Shipment shipment);
}

public interface IShipmentService
{
    Task<IReadOnlyList<ShipmentSummaryDto>> ListAsync(CancellationToken cancellationToken);

    Task<Result<ShipmentDto>> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<ShipmentDto>> CreateAsync(SaveShipmentRequest request, CancellationToken cancellationToken);

    Task<Result<ShipmentDto>> ChangeAsync(Guid id, SaveShipmentRequest request, CancellationToken cancellationToken);

    /// <summary>Nothing more is received from it, and nothing changes.</summary>
    Task<Result<ShipmentDto>> CloseAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<ShipmentDto>> ReopenAsync(Guid id, CancellationToken cancellationToken);
}
