using Zen36.Modules.Inventory.Application.Dtos;
using Zen36.Modules.Inventory.Domain;
using Zen36.SharedKernel;

namespace Zen36.Modules.Inventory.Application.Interfaces;

public interface IOfferRepository
{
    Task<IReadOnlyList<Offer>> ListAsync(CancellationToken cancellationToken);

    /// <summary>Approved, not stopped, and this day is between its first and last.</summary>
    Task<IReadOnlyList<Offer>> ListOnAsync(DateOnly day, CancellationToken cancellationToken);

    Task<Offer?> GetAsync(Guid id, bool track, CancellationToken cancellationToken);

    void Add(Offer offer);
}

public interface IOfferService
{
    Task<IReadOnlyList<OfferDto>> ListAsync(CancellationToken cancellationToken);

    Task<Result<OfferDto>> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<OfferDto>> CreateAsync(SaveOfferRequest request, CancellationToken cancellationToken);

    Task<Result<OfferDto>> CorrectAsync(Guid id, SaveOfferRequest request, CancellationToken cancellationToken);

    Task<Result<OfferDto>> ApproveAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken);

    Task<Result<OfferDto>> RejectAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken);

    Task<Result<OfferDto>> StopAsync(Guid id, CancellationToken cancellationToken);
}
