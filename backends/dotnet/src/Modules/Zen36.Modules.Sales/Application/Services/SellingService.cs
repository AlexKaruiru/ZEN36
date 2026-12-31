using FluentValidation;
using Microsoft.Extensions.Options;
using Zen36.Modules.Inventory.Contracts;
using Zen36.Modules.Ledger.Contracts;
using Zen36.Modules.Sales.Application.Dtos;
using Zen36.Modules.Sales.Application.Interfaces;
using Zen36.Modules.Sales.Application.Validators;
using Zen36.Modules.Sales.Domain;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Sales.Application.Services;

/// <summary>
/// Order → deliver → invoice. Deliveries take stock out through <see cref="IStockIssuing"/> (idempotent on the delivery's
/// source key); invoices become AR invoices through <see cref="IReceivablesService"/> (found again by our SIV number as
/// reference, if our own save was lost). No distributed transactions.
/// </summary>
// Not yet: invoicing straight from an order without a delivery (services), drop-ship.
// TODO(auth): approve/reject should also need a permission once roles exist.
public sealed class SellingService(
    ISalesRepository store,
    IReceivablesService receivables,
    SaleLineChecks checks,
    SaleOffers offers,
    OrderChecks orderChecks,
    IPriceService prices,
    IQuoteRepository quotes,
    IStockIssuing issuing,
    IChartOfAccounts chart,
    ISalesUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IClock clock,
    IApprovalPolicy approvals,
    IOptionsMonitor<SalesOptions> options,
    IValidator<CreateSalesOrderRequest> orderValidator,
    IValidator<CreateDeliveryRequest> deliveryValidator,
    IValidator<CreateSalesInvoiceRequest> invoiceValidator) : ISellingService
{
    public const string SourceModule = "sales";

    public async Task<IReadOnlyList<SalesOrderDto>> ListOrdersAsync(string? customerCode, OrderState? state, CancellationToken cancellationToken) =>
        (await store.ListOrdersAsync(customerCode?.Trim().ToUpperInvariant(), state, cancellationToken)).Select(o => o.ToDto()).ToList();

    public async Task<Result<SalesOrderDto>> GetOrderAsync(Guid id, CancellationToken cancellationToken) =>
        await store.GetOrderAsync(id, false, cancellationToken) is { } o ? o.ToDto() : SalesErrors.OrderNotFound(id);

    public Task<Result<SalesOrderDto>> CreateOrderAsync(CreateSalesOrderRequest request, CancellationToken cancellationToken) =>
        SaveOrderAsync(null, request, cancellationToken);

    public Task<Result<SalesOrderDto>> CorrectOrderAsync(Guid id, CreateSalesOrderRequest request, CancellationToken cancellationToken) =>
        SaveOrderAsync(id, request, cancellationToken);

    /// <summary>A new order, or one that waits for approval corrected (<paramref name="correctId"/>): the same checks.</summary>
    private async Task<Result<SalesOrderDto>> SaveOrderAsync(Guid? correctId, CreateSalesOrderRequest request, CancellationToken cancellationToken)
    {
        var validation = await orderValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return validation.ToError();
        }

        var customer = await receivables.GetCustomerAsync(request.CustomerCode, cancellationToken);
        if (customer is null)
        {
            return SalesErrors.CustomerNotFound(request.CustomerCode);
        }

        if (!customer.IsActive)
        {
            return SalesErrors.CustomerInactive(customer.Code);
        }

        var checkedRefs = await checks.CheckAsync(request.Lines, cancellationToken);
        if (checkedRefs.IsSuccess)
        {
            checkedRefs = await checks.CheckWarehouseAsync(request.Lines, request.WarehouseCode, cancellationToken);
        }

        if (checkedRefs.IsFailure)
        {
            return checkedRefs.Error;
        }

        var agreed = await prices.ForAsync(customer.Code, customer.CurrencyCode, request.OrderDate, cancellationToken);

        return await unitOfWork.InTransactionAsync<SalesOrderDto>(async ct =>
        {
            SalesOrder? existing = null;
            if (correctId is { } id)
            {
                await unitOfWork.LockAsync<SalesOrder>([id], ct);
                existing = await store.GetOrderAsync(id, true, ct);
                if (existing is null)
                {
                    return SalesErrors.OrderNotFound(id);
                }
            }

            SalesQuote? quote = null;
            if ((existing is null ? request.QuoteId : existing.QuoteId) is { } quoteId)
            {
                await unitOfWork.LockAsync<SalesQuote>([quoteId], ct);
                quote = await quotes.GetAsync(quoteId, true, ct);
                if (quote is null)
                {
                    return SalesErrors.QuoteNotFound(quoteId);
                }
            }

            IReadOnlyList<OrderLineInput> lines = SaleLineChecks.Inputs(request.Lines, agreed);
            if (request.WithOffers)
            {
                lines = quote is null ? await offers.TakeOffAsync(lines, customer.CurrencyCode, request.OrderDate, ct) : SaleOffers.AsQuoted(lines, quote);
            }

            var number = existing?.Number ?? $"SO-{await unitOfWork.NextNumberAsync("SO", ct):D6}";
            var created = SalesOrder.Create(
                number, customer.Code, customer.Name, customer.CurrencyCode, request.OrderDate, request.ExpectedDate, request.WarehouseCode,
                request.Reference, request.Notes,
                lines,
                options.CurrentValue.AmountDecimals);
            if (created.IsFailure)
            {
                return created.Error;
            }

            var order = existing ?? created.Value;
            if (existing is null)
            {
                if (quote is not null)
                {
                    var made = order.MadeFrom(quote, clock.Today);
                    if (made.IsFailure)
                    {
                        return made.Error;
                    }
                }

                store.Add(order);
            }
            else
            {
                var corrected = existing.Correct(created.Value);
                if (corrected.IsFailure)
                {
                    return corrected.Error;
                }

                await unitOfWork.SaveChangesAsync(ct); // before it can be approved by policy: lines change only while it waits
            }

            // Where nobody has to approve, an order the customer has no credit for still waits for someone who may allow it.
            await unitOfWork.LockAsync(CreditLock(order), ct);
            if (await orderChecks.StandingAsync(order, ct) is null or { IsGood: true })
            {
                order.ApplyApprovalPolicy(approvals, SalesOrder.RecordType, currentUser, clock.UtcNow);
            }

            await unitOfWork.SaveChangesAsync(ct);
            return order.ToDto();
        }, cancellationToken);
    }

    public async Task<Result<SalesOrderChecksDto>> CheckOrderAsync(Guid id, CancellationToken cancellationToken)
    {
        if (await store.GetOrderAsync(id, false, cancellationToken) is not { } order)
        {
            return SalesErrors.OrderNotFound(id);
        }

        var standing = await orderChecks.StandingAsync(order, cancellationToken);
        return new SalesOrderChecksDto(standing?.ToDto(), (await orderChecks.StockAsync(order, cancellationToken)).Select(s => s.ToDto()).ToList());
    }

    /// <summary>Checks the customer's credit first: over it, only someone who may allow it approves, and says why.</summary>
    public Task<Result<SalesOrderDto>> ApproveOrderAsync(Guid id, ApproveSalesOrderRequest? request, CancellationToken cancellationToken) =>
        WithOrderAsync(id, async (order, ct) =>
        {
            await unitOfWork.LockAsync(CreditLock(order), ct); // two orders of one customer: the second sees the first
            var standing = order.Status == ApprovalStatus.Pending ? await orderChecks.StandingAsync(order, ct) : null;
            if (standing is { IsGood: false })
            {
                if (request is not { AllowOverCredit: true })
                {
                    return SalesErrors.CreditStopped(order.CustomerName, standing.Reason);
                }

                if (!currentUser.HasPermission("sales.credit.override"))
                {
                    return SalesErrors.CreditNotAllowed;
                }

                if (string.IsNullOrWhiteSpace(request.Remarks))
                {
                    return SalesErrors.CreditReasonRequired;
                }

                order.AllowCredit(standing);
            }

            return order.Approve(currentUser, request?.Remarks, clock.UtcNow, request?.ChangedAt);
        }, cancellationToken);

    private static string CreditLock(SalesOrder order) => "sales.credit:" + order.CustomerCode;

    public Task<Result<SalesOrderDto>> RejectOrderAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        WithOrderAsync(id, o => o.Reject(currentUser, request?.Remarks, clock.UtcNow, request?.ChangedAt), cancellationToken);

    public Task<Result<SalesOrderDto>> CloseOrderAsync(Guid id, CancellationToken cancellationToken) => WithOrderAsync(id, o => o.Close(), cancellationToken);

    public Task<Result<SalesOrderDto>> CancelOrderAsync(Guid id, CancellationToken cancellationToken) => WithOrderAsync(id, o => o.Cancel(), cancellationToken);

    public async Task<IReadOnlyList<DeliveryDto>> ListDeliveriesAsync(Guid? orderId, CancellationToken cancellationToken) =>
        (await store.ListDeliveriesAsync(orderId, cancellationToken)).Select(r => r.ToDto()).ToList();

    public async Task<Result<DeliveryDto>> GetDeliveryAsync(Guid id, CancellationToken cancellationToken) =>
        await store.GetDeliveryAsync(id, false, cancellationToken) is { } r ? r.ToDto() : SalesErrors.DeliveryNotFound(id);

    public async Task<Result<DeliveryDto>> CreateDeliveryAsync(CreateDeliveryRequest request, CancellationToken cancellationToken)
    {
        var validation = await deliveryValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return validation.ToError();
        }

        return await unitOfWork.InTransactionAsync<DeliveryDto>(async ct =>
        {
            await unitOfWork.LockAsync<SalesOrder>([request.OrderId], ct);
            var order = await store.GetOrderAsync(request.OrderId, true, ct);
            if (order is null)
            {
                return SalesErrors.OrderNotFound(request.OrderId);
            }

            if (await store.AnyOpenDeliveryAsync(order.Id, ct))
            {
                return SalesErrors.DeliveryOpen(order.Number);
            }

            var number = $"DN-{await unitOfWork.NextNumberAsync("DN", ct):D6}";
            var created = Delivery.Create(number, order, request.Date, request.Notes, request.Lines.Select(l => (l.LineNo, l.Quantity)).ToList());
            if (created.IsFailure)
            {
                return created.Error;
            }

            var delivery = created.Value;
            delivery.ApplyApprovalPolicy(approvals, Delivery.RecordType, currentUser, clock.UtcNow);
            store.Add(delivery);
            await unitOfWork.SaveChangesAsync(ct);
            var posted = await PostDeliveryIfApprovedAsync(delivery, order, ct);
            return posted.IsFailure ? posted.Error : delivery.ToDto();
        }, cancellationToken);
    }

    public Task<Result<DeliveryDto>> ApproveDeliveryAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        WithDeliveryAsync(id, async (delivery, order, ct) =>
        {
            var approved = delivery.Approve(currentUser, request?.Remarks, clock.UtcNow, request?.ChangedAt);
            return approved.IsFailure ? approved : await PostDeliveryIfApprovedAsync(delivery, order, ct);
        }, cancellationToken);

    public Task<Result<DeliveryDto>> RejectDeliveryAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        WithDeliveryAsync(id, async (delivery, _, ct) =>
        {
            var rejected = delivery.Reject(currentUser, request?.Remarks, clock.UtcNow, request?.ChangedAt);
            if (rejected.IsSuccess)
            {
                await unitOfWork.SaveChangesAsync(ct);
            }

            return rejected;
        }, cancellationToken);

    public async Task<Result<DeliveryDto>> PostDeliveryAsync(Guid id, CancellationToken cancellationToken)
    {
        var result = await WithDeliveryAsync(id, (delivery, order, ct) =>
            delivery.ReadyToPost ? PostDeliveryIfApprovedAsync(delivery, order, ct) : Task.FromResult<Result>(SalesErrors.NotPostable(delivery.Number)), cancellationToken);
        return result is { IsSuccess: true, Value.PostingError: { } reason } ? SalesErrors.PostingFailed(result.Value.Number, reason) : result;
    }

    public async Task<IReadOnlyList<SalesInvoiceDto>> ListInvoicesAsync(Guid? orderId, CancellationToken cancellationToken) =>
        (await store.ListInvoicesAsync(orderId, cancellationToken)).Select(i => i.ToDto()).ToList();

    public async Task<Result<SalesInvoiceDto>> GetInvoiceAsync(Guid id, CancellationToken cancellationToken) =>
        await store.GetInvoiceAsync(id, cancellationToken) is { } i ? i.ToDto() : SalesErrors.InvoiceNotFound(id);

    public async Task<Result<SalesInvoiceDto>> CreateInvoiceAsync(CreateSalesInvoiceRequest request, CancellationToken cancellationToken)
    {
        var validation = await invoiceValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return validation.ToError();
        }

        return await unitOfWork.InTransactionAsync<SalesInvoiceDto>(async ct =>
        {
            await unitOfWork.LockAsync<SalesOrder>([request.OrderId], ct);
            var order = await store.GetOrderAsync(request.OrderId, true, ct);
            if (order is null)
            {
                return SalesErrors.OrderNotFound(request.OrderId);
            }

            var number = $"SIV-{await unitOfWork.NextNumberAsync("SIV", ct):D6}";
            var created = SalesInvoice.Create(number, order, request.InvoiceDate, request.Lines.Select(l => (l.LineNo, l.Quantity)).ToList());
            if (created.IsFailure)
            {
                return created.Error;
            }

            // An AR invoice with our number may exist already, if our last save was lost after it was created
            // (the number counter rolled back with that save, so the same number comes round again).
            var invoice = created.Value;
            var existing = await receivables.FindInvoiceAsync(order.CustomerCode, number, ct);
            if (existing is not null)
            {
                invoice.LinkArInvoice(existing.InvoiceId, existing.Number, existing.GrossTotal);
            }
            else
            {
                var booked = await receivables.CreateInvoiceAsync(
                    new CreateArInvoiceCommand(
                        order.CustomerCode, invoice.InvoiceDate, number, $"Sales order {order.Number}",
                        invoice.ArLines(order).Select(l => new ArInvoiceLineInput(l.Description, l.Account, l.Quantity, l.UnitPrice, l.TaxCode)).ToList(),
                        SourceModule, CreditChecked: true), // on the order; what was delivered must be billed
                    ct);
                if (booked.IsFailure)
                {
                    return booked.Error;
                }

                invoice.LinkArInvoice(booked.Value.InvoiceId, booked.Value.Number, booked.Value.GrossTotal);
            }

            var invoiced = order.Invoice(invoice.Quantities());
            if (invoiced.IsFailure)
            {
                return invoiced.Error;
            }

            store.Add(invoice);
            await unitOfWork.SaveChangesAsync(ct);
            return invoice.ToDto();
        }, cancellationToken);
    }

    private async Task<Result> PostDeliveryIfApprovedAsync(Delivery delivery, SalesOrder order, CancellationToken ct)
    {
        if (!delivery.ReadyToPost)
        {
            return Result.Success();
        }

        var fits = order.CanDeliver(delivery.Quantities());
        if (fits.IsFailure)
        {
            return fits;
        }

        string? stockNumber = null;
        if (delivery.HasStock)
        {
            var costOfSales = await chart.CostOfSalesAsync(options.CurrentValue, ct);
            if (costOfSales.IsFailure)
            {
                return costOfSales.Error;
            }

            if (await orderChecks.PromisedToOthersAsync(order, delivery, ct) is { } promised)
            {
                delivery.MarkPostingFailed(promised);
                await unitOfWork.SaveChangesAsync(ct);
                return Result.Success();
            }

            var delivered = await issuing.IssueAsync(
                new IssueStockCommand(
                    delivery.SourceKey, SourceModule, delivery.VerifiedBy ?? currentUser.UserName ?? "system", delivery.Date, delivery.WarehouseCode!, costOfSales.Value,
                    delivery.Number, delivery.Lines.Where(l => l.ItemCode is not null).Select(l => new IssueStockLine(l.ItemCode!, l.Quantity)).ToList(), order.CustomerName),
                ct);
            var refusal = delivered.IsFailure ? delivered.Error.Message : delivered.Value.Posted ? null : delivered.Value.PostingError ?? "not posted";
            if (refusal is not null)
            {
                delivery.MarkPostingFailed(refusal);
                await unitOfWork.SaveChangesAsync(ct);
                return Result.Success();
            }

            stockNumber = delivered.Value.Number;
        }

        var applied = order.Deliver(delivery.Quantities());
        if (applied.IsFailure)
        {
            return applied;
        }

        delivery.MarkPosted(stockNumber, clock.UtcNow);
        await unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }

    private Task<Result<SalesOrderDto>> WithOrderAsync(Guid id, Func<SalesOrder, Result> change, CancellationToken cancellationToken) =>
        WithOrderAsync(id, (order, _) => Task.FromResult(change(order)), cancellationToken);

    private Task<Result<SalesOrderDto>> WithOrderAsync(Guid id, Func<SalesOrder, CancellationToken, Task<Result>> change, CancellationToken cancellationToken) =>
        unitOfWork.InTransactionAsync<SalesOrderDto>(async ct =>
        {
            await unitOfWork.LockAsync<SalesOrder>([id], ct);
            var order = await store.GetOrderAsync(id, true, ct);
            if (order is null)
            {
                return SalesErrors.OrderNotFound(id);
            }

            var done = await change(order, ct);
            if (done.IsFailure)
            {
                return done.Error;
            }

            if (order.QuoteId is { } quoteId && (order.Status == ApprovalStatus.Rejected || order.State == OrderState.Cancelled))
            {
                await unitOfWork.LockAsync<SalesQuote>([quoteId], ct);
                (await quotes.GetAsync(quoteId, true, ct))?.Reopen(order.Id);
            }

            await unitOfWork.SaveChangesAsync(ct);
            return order.ToDto();
        }, cancellationToken);

    private Task<Result<DeliveryDto>> WithDeliveryAsync(Guid id, Func<Delivery, SalesOrder, CancellationToken, Task<Result>> work, CancellationToken cancellationToken) =>
        unitOfWork.InTransactionAsync<DeliveryDto>(async ct =>
        {
            var found = await store.GetDeliveryAsync(id, false, ct);
            if (found is null)
            {
                return SalesErrors.DeliveryNotFound(id);
            }

            // Same lock order as creating a delivery or an invoice: order first, then delivery.
            await unitOfWork.LockAsync<SalesOrder>([found.OrderId], ct);
            await unitOfWork.LockAsync<Delivery>([id], ct);
            var delivery = await store.GetDeliveryAsync(id, true, ct);
            var order = await store.GetOrderAsync(found.OrderId, true, ct);
            if (delivery is null || order is null)
            {
                return SalesErrors.DeliveryNotFound(id);
            }

            var done = await work(delivery, order, ct);
            return done.IsFailure ? done.Error : delivery.ToDto();
        }, cancellationToken);
}
