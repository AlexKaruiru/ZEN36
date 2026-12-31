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

    /// <param name="cashier">Only this cashier's shifts; null = everyone's.</param>
    Task<IReadOnlyList<Shift>> ListShiftsAsync(string? tillCode, bool openOnly, string? cashier, CancellationToken cancellationToken);

    Task<Shift?> GetShiftAsync(Guid id, bool track, CancellationToken cancellationToken);

    Task<Shift?> GetOpenShiftAsync(Guid tillId, CancellationToken cancellationToken);

    void Add(Shift shift);

    Task<IReadOnlyList<PosSale>> ListSalesAsync(Guid shiftId, CancellationToken cancellationToken);

    Task<PosSale?> GetSaleAsync(Guid id, bool track, CancellationToken cancellationToken);

    Task<PosSale?> FindSaleAsync(string clientReference, CancellationToken cancellationToken);

    void Add(PosSale sale);

    /// <summary>Still held at any till of the warehouse, oldest first.</summary>
    Task<IReadOnlyList<HeldSale>> ListHeldAsync(string warehouseCode, CancellationToken cancellationToken);

    Task<HeldSale?> GetHeldAsync(Guid id, CancellationToken cancellationToken);

    Task<HeldSale?> FindHeldAsync(string clientReference, CancellationToken cancellationToken);

    void Add(HeldSale held);

    Task<IReadOnlyList<CashReason>> ListCashReasonsAsync(CancellationToken cancellationToken);

    Task<CashReason?> GetCashReasonAsync(string code, CancellationToken cancellationToken);

    void Add(CashReason reason);

    /// <summary>Of one shift, oldest first, the voided ones included.</summary>
    Task<IReadOnlyList<CashMovement>> ListCashMovementsAsync(Guid shiftId, CancellationToken cancellationToken);

    Task<CashMovement?> GetCashMovementAsync(Guid id, CancellationToken cancellationToken);

    void Add(CashMovement movement);

    /// <summary>Sold from the warehouse but not issued from stock yet (that happens at cash-up), by item code.</summary>
    Task<IReadOnlyDictionary<string, decimal>> SoldNotIssuedAsync(string warehouseCode, CancellationToken cancellationToken);

    /// <summary>What each item last sold for since <paramref name="since"/>, on any till.</summary>
    Task<IReadOnlyList<LastPrice>> LastPricesAsync(DateTimeOffset since, CancellationToken cancellationToken);
}

public sealed record LastPrice(string ItemCode, decimal UnitPrice, string? TaxCode);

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

    Task<Result<ShiftDto>> EndSellingAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<ShiftDto>> CloseShiftAsync(Guid id, CloseShiftRequest request, CancellationToken cancellationToken);

    Task<Result<ShiftDto>> RetryShiftPostingAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<IReadOnlyList<SaleDto>>> ListSalesAsync(Guid shiftId, CancellationToken cancellationToken);

    Task<Result<SaleDto>> GetSaleAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Created true for a new sale, false when the client reference was already synced.</summary>
    Task<Result<(SaleDto Sale, bool Created)>> CreateSaleAsync(CreateSaleRequest request, CancellationToken cancellationToken);

    Task<Result<SaleDto>> VoidSaleAsync(Guid id, VoidSaleRequest request, CancellationToken cancellationToken);
}

/// <summary>Baskets set aside; any till of the same warehouse can take one back.</summary>
public interface IHeldSaleService
{
    Task<Result<IReadOnlyList<HeldSaleDto>>> ListAsync(Guid shiftId, CancellationToken cancellationToken);

    Task<Result<HeldSaleDto>> HoldAsync(Guid shiftId, HoldSaleRequest request, CancellationToken cancellationToken);

    Task<Result<HeldSaleDto>> RecallAsync(Guid shiftId, Guid heldId, CancellationToken cancellationToken);

    Task<Result<HeldSaleDto>> DiscardAsync(Guid shiftId, Guid heldId, CancellationToken cancellationToken);
}

/// <summary>Cash into and out of a drawer other than by selling, and the reasons a cashier can pick.</summary>
public interface ICashMovementService
{
    Task<IReadOnlyList<CashReasonDto>> ListReasonsAsync(CancellationToken cancellationToken);

    Task<Result<CashReasonDto>> CreateReasonAsync(CreateCashReasonRequest request, CancellationToken cancellationToken);

    Task<Result<CashReasonDto>> SetReasonActiveAsync(string code, SetActiveRequest request, CancellationToken cancellationToken);

    Task<Result<IReadOnlyList<CashMovementDto>>> ListAsync(Guid shiftId, CancellationToken cancellationToken);

    Task<Result<CashMovementDto>> RecordAsync(Guid shiftId, RecordCashRequest request, CancellationToken cancellationToken);

    Task<Result<CashMovementDto>> VoidAsync(Guid shiftId, Guid id, VoidSaleRequest request, CancellationToken cancellationToken);
}

public interface ITillCatalogService
{
    /// <summary>What a till can sell: items with stock and last price, and the tax codes to choose from.</summary>
    Task<Result<TillCatalogDto>> GetAsync(string tillCode, CancellationToken cancellationToken);
}
