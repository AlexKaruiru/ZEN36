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
// Not yet: quotes, price lists and discounts, credit-limit check on the order, returns and credit notes,
// invoicing straight from an order without a delivery (services), drop-ship.
// TODO(auth): approve/reject should also need a permission once roles exist.
public sealed class SellingService(
    ISalesRepository store,
    IReceivablesService receivables,
    IInventoryCatalog catalog,
    IStockIssuing issuing,
    IChartOfAccounts chart,
    ITaxService taxes,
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

    private static readonly string[] Income = ["Income"];
    private static readonly string[] Expense = ["Expense"];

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

        var checkedRefs = await CheckReferencesAsync(request, customer, cancellationToken);
        if (checkedRefs.IsFailure)
        {
            return checkedRefs.Error;
        }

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

            var number = existing?.Number ?? $"SO-{await unitOfWork.NextNumberAsync("SO", ct):D6}";
            var created = SalesOrder.Create(
                number, customer.Code, customer.Name, customer.CurrencyCode, request.OrderDate, request.ExpectedDate, request.WarehouseCode,
                request.Reference, request.Notes,
                request.Lines.Select(l => new OrderLineInput(l.ItemCode, l.IncomeAccountCode, l.Description, l.Quantity, l.UnitPrice, l.TaxCode)).ToList(),
                options.CurrentValue.AmountDecimals);
            if (created.IsFailure)
            {
                return created.Error;
            }

            var order = existing ?? created.Value;
            if (existing is null)
            {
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

            order.ApplyApprovalPolicy(approvals, SalesOrder.RecordType, currentUser, clock.UtcNow);
            await unitOfWork.SaveChangesAsync(ct);
            return order.ToDto();
        }, cancellationToken);
    }

    public Task<Result<SalesOrderDto>> ApproveOrderAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        WithOrderAsync(id, o => o.Approve(currentUser, request?.Remarks, clock.UtcNow, request?.ChangedAt), cancellationToken);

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
                        SourceModule),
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
            var costOfSales = await CostOfSalesAccountAsync(ct);
            if (costOfSales.IsFailure)
            {
                return costOfSales.Error;
            }

            var delivered = await issuing.IssueAsync(
                new IssueStockCommand(
                    delivery.SourceKey, SourceModule, delivery.VerifiedBy ?? currentUser.UserName ?? "system", delivery.Date, delivery.WarehouseCode!, costOfSales.Value,
                    delivery.Number, delivery.Lines.Where(l => l.ItemCode is not null).Select(l => new IssueStockLine(l.ItemCode!, l.Quantity)).ToList()),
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

    private async Task<Result<string>> CostOfSalesAccountAsync(CancellationToken ct)
    {
        var code = options.CurrentValue.CostOfSalesAccountCode?.Trim();
        if (string.IsNullOrEmpty(code))
        {
            return SalesErrors.CostOfSalesAccountNotSet;
        }

        var account = await CheckAccountsAsync([(code, Expense)], ct);
        return account.IsFailure ? account.Error : code;
    }

    private async Task<Result> CheckReferencesAsync(CreateSalesOrderRequest request, CustomerInfo customer, CancellationToken ct)
    {
        var itemCodes = request.Lines.Where(l => !string.IsNullOrWhiteSpace(l.ItemCode)).Select(l => l.ItemCode!.Trim().ToUpperInvariant()).Distinct().ToList();
        if (itemCodes.Count > 0)
        {
            var found = (await catalog.GetItemsAsync(itemCodes, ct)).ToDictionary(i => i.Code);
            foreach (var code in itemCodes)
            {
                if (!found.TryGetValue(code, out var item))
                {
                    return SalesErrors.ItemNotFound(code);
                }

                if (!item.IsActive)
                {
                    return SalesErrors.ItemInactive(code);
                }
            }

            if (string.IsNullOrWhiteSpace(request.WarehouseCode) || await catalog.GetWarehouseAsync(request.WarehouseCode, ct) is not { IsActive: true })
            {
                return string.IsNullOrWhiteSpace(request.WarehouseCode) ? SalesErrors.WarehouseRequired : SalesErrors.WarehouseNotFound(request.WarehouseCode);
            }
        }

        var accounts = request.Lines.Where(l => !string.IsNullOrWhiteSpace(l.IncomeAccountCode))
            .Select(l => (l.IncomeAccountCode.Trim(), Income)).Distinct().ToList();
        if (accounts.Count > 0)
        {
            var checkedAccounts = await CheckAccountsAsync(accounts, ct);
            if (checkedAccounts.IsFailure)
            {
                return checkedAccounts;
            }
        }

        foreach (var taxCode in request.Lines.Where(l => !string.IsNullOrWhiteSpace(l.TaxCode)).Select(l => l.TaxCode!.Trim().ToUpperInvariant()).Distinct())
        {
            var tax = await taxes.CalculateAsync(taxCode, 100m, inclusive: false, ct);
            if (tax.IsFailure)
            {
                return tax.Error;
            }
        }

        return Result.Success();
    }

    private async Task<Result> CheckAccountsAsync(IReadOnlyList<(string Code, string[] Types)> wanted, CancellationToken ct)
    {
        var found = (await chart.GetAsync(wanted.Select(w => w.Code).Distinct().ToList(), ct)).ToDictionary(a => a.Code);
        foreach (var (code, types) in wanted)
        {
            if (!found.TryGetValue(code, out var account))
            {
                return SalesErrors.AccountNotFound(code);
            }

            if (!account.IsActive)
            {
                return SalesErrors.AccountInactive(code);
            }

            if (!types.Contains(account.Type))
            {
                return SalesErrors.AccountWrongType(code, string.Join(" or ", types));
            }
        }

        return Result.Success();
    }

    private Task<Result<SalesOrderDto>> WithOrderAsync(Guid id, Func<SalesOrder, Result> change, CancellationToken cancellationToken) =>
        unitOfWork.InTransactionAsync<SalesOrderDto>(async ct =>
        {
            await unitOfWork.LockAsync<SalesOrder>([id], ct);
            var order = await store.GetOrderAsync(id, true, ct);
            if (order is null)
            {
                return SalesErrors.OrderNotFound(id);
            }

            var done = change(order);
            if (done.IsFailure)
            {
                return done.Error;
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
