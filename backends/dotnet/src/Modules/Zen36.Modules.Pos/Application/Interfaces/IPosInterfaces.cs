using Zen36.Modules.Pos.Application.Dtos;
using Zen36.Modules.Pos.Domain;
using Zen36.SharedKernel;

namespace Zen36.Modules.Pos.Application.Interfaces;

public interface IPosRepository
{
    Task<IReadOnlyList<PaymentMethod>> ListMethodsAsync(CancellationToken cancellationToken);

    Task<PaymentMethod?> GetMethodAsync(string code, CancellationToken cancellationToken);

    void Add(PaymentMethod method);

    Task<IReadOnlyList<Till>> ListTillsAsync(CancellationToken cancellationToken);

    Task<Till?> GetTillAsync(string code, CancellationToken cancellationToken);

    void Add(Till till);

    Task<IReadOnlyList<Shift>> ListShiftsAsync(string? tillCode, bool openOnly, CancellationToken cancellationToken);

    Task<Shift?> GetShiftAsync(Guid id, bool track, CancellationToken cancellationToken);

    Task<Shift?> GetOpenShiftAsync(Guid tillId, CancellationToken cancellationToken);

    void Add(Shift shift);

    Task<IReadOnlyList<PosSale>> ListSalesAsync(Guid shiftId, CancellationToken cancellationToken);

    Task<PosSale?> GetSaleAsync(Guid id, bool track, CancellationToken cancellationToken);

    Task<PosSale?> FindSaleAsync(string clientReference, CancellationToken cancellationToken);

    void Add(PosSale sale);
}

public interface IPosUnitOfWork
{
    Task SaveChangesAsync(CancellationToken cancellationToken);

    /// <summary>False on a unique-key clash (same code, a second open shift, a sale synced twice at once).</summary>
    Task<bool> TrySaveChangesAsync(CancellationToken cancellationToken);

    Task<Result<T>> InTransactionAsync<T>(Func<CancellationToken, Task<Result<T>>> work, CancellationToken cancellationToken);

    Task<long> NextNumberAsync(string series, CancellationToken cancellationToken);

    Task LockAsync<TEntity>(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
        where TEntity : class;
}

public interface IPosService
{
    Task<IReadOnlyList<PaymentMethodDto>> ListMethodsAsync(CancellationToken cancellationToken);

    Task<Result<PaymentMethodDto>> CreateMethodAsync(CreatePaymentMethodRequest request, CancellationToken cancellationToken);

    Task<Result<PaymentMethodDto>> SetMethodActiveAsync(string code, SetActiveRequest request, CancellationToken cancellationToken);

    Task<IReadOnlyList<TillDto>> ListTillsAsync(CancellationToken cancellationToken);

    Task<Result<TillDto>> CreateTillAsync(CreateTillRequest request, CancellationToken cancellationToken);

    Task<Result<TillDto>> SetTillActiveAsync(string code, SetActiveRequest request, CancellationToken cancellationToken);

    Task<IReadOnlyList<ShiftDto>> ListShiftsAsync(string? tillCode, bool openOnly, CancellationToken cancellationToken);

    Task<Result<ShiftDto>> GetShiftAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<ShiftDto>> OpenShiftAsync(OpenShiftRequest request, CancellationToken cancellationToken);

    Task<Result<ShiftDto>> CloseShiftAsync(Guid id, CloseShiftRequest request, CancellationToken cancellationToken);

    Task<Result<ShiftDto>> RetryShiftPostingAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<IReadOnlyList<SaleDto>>> ListSalesAsync(Guid shiftId, CancellationToken cancellationToken);

    Task<Result<SaleDto>> GetSaleAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Created true for a new sale, false when the client reference was already synced.</summary>
    Task<Result<(SaleDto Sale, bool Created)>> CreateSaleAsync(CreateSaleRequest request, CancellationToken cancellationToken);

    Task<Result<SaleDto>> VoidSaleAsync(Guid id, VoidSaleRequest request, CancellationToken cancellationToken);
}
