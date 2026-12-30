using Zen36.Modules.Sales.Application.Dtos;
using Zen36.Modules.Sales.Domain;
using Zen36.SharedKernel;

namespace Zen36.Modules.Sales.Application.Interfaces;

public interface ISalesRepository
{
    Task<IReadOnlyList<SalesOrder>> ListOrdersAsync(string? customerCode, OrderState? state, CancellationToken cancellationToken);

    Task<SalesOrder?> GetOrderAsync(Guid id, bool track, CancellationToken cancellationToken);

    /// <summary>The customer's approved orders with something left to invoice.</summary>
    Task<IReadOnlyList<SalesOrder>> ListUnbilledOrdersAsync(string customerCode, CancellationToken cancellationToken);

    /// <summary>What approved, open orders still have to deliver from stock.</summary>
    Task<IReadOnlyList<PromisedStock>> ListPromisedAsync(CancellationToken cancellationToken);

    void Add(SalesOrder order);

    Task<IReadOnlyList<Delivery>> ListDeliveriesAsync(Guid? orderId, CancellationToken cancellationToken);

    Task<Delivery?> GetDeliveryAsync(Guid id, bool track, CancellationToken cancellationToken);

    /// <summary>Not rejected and not yet posted.</summary>
    Task<bool> AnyOpenDeliveryAsync(Guid orderId, CancellationToken cancellationToken);

    void Add(Delivery delivery);

    Task<IReadOnlyList<SalesInvoice>> ListInvoicesAsync(Guid? orderId, CancellationToken cancellationToken);

    Task<SalesInvoice?> GetInvoiceAsync(Guid id, CancellationToken cancellationToken);

    void Add(SalesInvoice invoice);
}

public interface ISalesReturnRepository
{
    Task<IReadOnlyList<SalesReturn>> ListAsync(Guid? orderId, CancellationToken cancellationToken);

    Task<SalesReturn?> GetAsync(Guid id, bool track, CancellationToken cancellationToken);

    void Add(SalesReturn salesReturn);
}

public interface ISalesReturnService
{
    Task<IReadOnlyList<SalesReturnDto>> ListAsync(Guid? orderId, CancellationToken cancellationToken);

    Task<Result<SalesReturnDto>> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<SalesReturnDto>> CreateAsync(CreateSalesReturnRequest request, CancellationToken cancellationToken);

    Task<Result<SalesReturnDto>> ApproveAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken);

    Task<Result<SalesReturnDto>> RejectAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken);

    /// <summary>Books an approved return again after a refusal.</summary>
    Task<Result<SalesReturnDto>> PostAsync(Guid id, CancellationToken cancellationToken);
}

public interface ISalesUnitOfWork
{
    Task SaveChangesAsync(CancellationToken cancellationToken);

    Task<Result<T>> InTransactionAsync<T>(Func<CancellationToken, Task<Result<T>>> work, CancellationToken cancellationToken);

    /// <summary>Next gap-free number in a series. Call inside a transaction.</summary>
    Task<long> NextNumberAsync(string series, CancellationToken cancellationToken);

    /// <summary>One at a time for everything that uses this name, until the transaction ends.</summary>
    Task LockAsync(string name, CancellationToken cancellationToken);

    /// <summary>Row-locks (FOR UPDATE, in id order) until the transaction ends. Load the rows after locking.</summary>
    Task LockAsync<TEntity>(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
        where TEntity : class;
}

public interface ISellingService
{
    Task<IReadOnlyList<SalesOrderDto>> ListOrdersAsync(string? customerCode, OrderState? state, CancellationToken cancellationToken);

    Task<Result<SalesOrderDto>> GetOrderAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>The customer's credit and the stock for an order, before someone approves or delivers it.</summary>
    Task<Result<SalesOrderChecksDto>> CheckOrderAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<SalesOrderDto>> CreateOrderAsync(CreateSalesOrderRequest request, CancellationToken cancellationToken);

    Task<Result<SalesOrderDto>> CorrectOrderAsync(Guid id, CreateSalesOrderRequest request, CancellationToken cancellationToken);

    Task<Result<SalesOrderDto>> ApproveOrderAsync(Guid id, ApproveSalesOrderRequest? request, CancellationToken cancellationToken);

    Task<Result<SalesOrderDto>> RejectOrderAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken);

    Task<Result<SalesOrderDto>> CloseOrderAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<SalesOrderDto>> CancelOrderAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<DeliveryDto>> ListDeliveriesAsync(Guid? orderId, CancellationToken cancellationToken);

    Task<Result<DeliveryDto>> GetDeliveryAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<DeliveryDto>> CreateDeliveryAsync(CreateDeliveryRequest request, CancellationToken cancellationToken);

    Task<Result<DeliveryDto>> ApproveDeliveryAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken);

    Task<Result<DeliveryDto>> RejectDeliveryAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken);

    Task<Result<DeliveryDto>> PostDeliveryAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<SalesInvoiceDto>> ListInvoicesAsync(Guid? orderId, CancellationToken cancellationToken);

    Task<Result<SalesInvoiceDto>> GetInvoiceAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<SalesInvoiceDto>> CreateInvoiceAsync(CreateSalesInvoiceRequest request, CancellationToken cancellationToken);
}
