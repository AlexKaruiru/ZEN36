using Zen36.Modules.Procurement.Application.Dtos;
using Zen36.Modules.Procurement.Domain;
using Zen36.SharedKernel;

namespace Zen36.Modules.Procurement.Application.Interfaces;

public interface IProcRepository
{
    Task<IReadOnlyList<PurchaseOrder>> ListOrdersAsync(string? supplierCode, OrderState? state, CancellationToken cancellationToken);

    Task<PurchaseOrder?> GetOrderAsync(Guid id, bool track, CancellationToken cancellationToken);

    void Add(PurchaseOrder order);

    Task<IReadOnlyList<GoodsReceipt>> ListReceiptsAsync(Guid? orderId, CancellationToken cancellationToken);

    Task<GoodsReceipt?> GetReceiptAsync(Guid id, bool track, CancellationToken cancellationToken);

    /// <summary>Not rejected and not yet posted.</summary>
    Task<bool> AnyOpenReceiptAsync(Guid orderId, CancellationToken cancellationToken);

    void Add(GoodsReceipt receipt);

    Task<IReadOnlyList<SupplierInvoice>> ListInvoicesAsync(Guid? orderId, CancellationToken cancellationToken);

    Task<SupplierInvoice?> GetInvoiceAsync(Guid id, CancellationToken cancellationToken);

    void Add(SupplierInvoice invoice);
}

public interface IPurchaseReturnRepository
{
    Task<IReadOnlyList<PurchaseReturn>> ListAsync(Guid? orderId, CancellationToken cancellationToken);

    Task<PurchaseReturn?> GetAsync(Guid id, bool track, CancellationToken cancellationToken);

    void Add(PurchaseReturn purchaseReturn);
}

public interface IPurchaseReturnService
{
    Task<IReadOnlyList<PurchaseReturnDto>> ListAsync(Guid? orderId, CancellationToken cancellationToken);

    Task<Result<PurchaseReturnDto>> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<PurchaseReturnDto>> CreateAsync(CreatePurchaseReturnRequest request, CancellationToken cancellationToken);

    Task<Result<PurchaseReturnDto>> ApproveAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken);

    Task<Result<PurchaseReturnDto>> RejectAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken);

    /// <summary>Books an approved return again after a refusal.</summary>
    Task<Result<PurchaseReturnDto>> PostAsync(Guid id, CancellationToken cancellationToken);
}

public interface ILandedCostRepository
{
    Task<IReadOnlyList<LandedCost>> ListAsync(CancellationToken cancellationToken);

    Task<LandedCost?> GetAsync(Guid id, bool track, CancellationToken cancellationToken);

    void Add(LandedCost landedCost);
}

public interface ILandedCostService
{
    Task<IReadOnlyList<LandedCostDto>> ListAsync(CancellationToken cancellationToken);

    Task<Result<LandedCostDto>> GetAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>What each item would cost. Saves nothing.</summary>
    Task<Result<IReadOnlyList<LandedCostItemDto>>> PreviewAsync(CreateLandedCostRequest request, CancellationToken cancellationToken);

    Task<Result<LandedCostDto>> CreateAsync(CreateLandedCostRequest request, CancellationToken cancellationToken);

    Task<Result<LandedCostDto>> ApproveAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken);

    Task<Result<LandedCostDto>> RejectAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken);

    /// <summary>Books an approved one again after a refusal.</summary>
    Task<Result<LandedCostDto>> PostAsync(Guid id, CancellationToken cancellationToken);
}

public interface IProcUnitOfWork
{
    Task SaveChangesAsync(CancellationToken cancellationToken);

    Task<Result<T>> InTransactionAsync<T>(Func<CancellationToken, Task<Result<T>>> work, CancellationToken cancellationToken);

    /// <summary>Next gap-free number in a series. Call inside a transaction.</summary>
    Task<long> NextNumberAsync(string series, CancellationToken cancellationToken);

    /// <summary>Row-locks (FOR UPDATE, in id order) until the transaction ends. Load the rows after locking.</summary>
    Task LockAsync<TEntity>(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
        where TEntity : class;
}

public interface IPurchasingService
{
    Task<IReadOnlyList<PurchaseOrderDto>> ListOrdersAsync(string? supplierCode, OrderState? state, CancellationToken cancellationToken);

    Task<Result<PurchaseOrderDto>> GetOrderAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<PurchaseOrderDto>> CreateOrderAsync(CreatePurchaseOrderRequest request, CancellationToken cancellationToken);

    Task<Result<PurchaseOrderDto>> CorrectOrderAsync(Guid id, CreatePurchaseOrderRequest request, CancellationToken cancellationToken);

    Task<Result<PurchaseOrderDto>> ApproveOrderAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken);

    Task<Result<PurchaseOrderDto>> RejectOrderAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken);

    Task<Result<PurchaseOrderDto>> CloseOrderAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<PurchaseOrderDto>> CancelOrderAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<GoodsReceiptDto>> ListReceiptsAsync(Guid? orderId, CancellationToken cancellationToken);

    Task<Result<GoodsReceiptDto>> GetReceiptAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<GoodsReceiptDto>> CreateReceiptAsync(CreateGoodsReceiptRequest request, CancellationToken cancellationToken);

    Task<Result<GoodsReceiptDto>> ApproveReceiptAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken);

    Task<Result<GoodsReceiptDto>> RejectReceiptAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken);

    Task<Result<GoodsReceiptDto>> PostReceiptAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<SupplierInvoiceDto>> ListInvoicesAsync(Guid? orderId, CancellationToken cancellationToken);

    Task<Result<SupplierInvoiceDto>> GetInvoiceAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<SupplierInvoiceDto>> CreateInvoiceAsync(CreateSupplierInvoiceRequest request, CancellationToken cancellationToken);
}
