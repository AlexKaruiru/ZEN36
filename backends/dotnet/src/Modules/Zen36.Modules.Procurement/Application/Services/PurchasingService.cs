using FluentValidation;
using Microsoft.Extensions.Options;
using Zen36.Modules.Inventory.Contracts;
using Zen36.Modules.Ledger.Contracts;
using Zen36.Modules.Procurement.Application.Dtos;
using Zen36.Modules.Procurement.Application.Interfaces;
using Zen36.Modules.Procurement.Application.Validators;
using Zen36.Modules.Procurement.Domain;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Procurement.Application.Services;

/// <summary>
/// Order → receive → invoice. Receipts reach Inventory through <see cref="IStockReceiving"/> (idempotent on the receipt's
/// source key); invoices become AP bills through <see cref="IPayablesService"/> (found again by supplier invoice number
/// and our PI number as reference, if our own save was lost). No distributed transactions.
/// </summary>
// Not yet: requisitions, RFQs/tenders, price tolerance and price variance, foreign-currency stock orders,
// budget commitments.
// TODO(auth): approve/reject should also need a permission once roles exist.
public sealed class PurchasingService(
    IProcRepository store,
    IShipmentRepository shipments,
    IPayablesService payables,
    IInventoryCatalog catalog,
    IStockReceiving receiving,
    IChartOfAccounts chart,
    ITaxService taxes,
    IExchangeRateService exchange,
    IProcUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IClock clock,
    IApprovalPolicy approvals,
    IOptionsMonitor<ProcurementOptions> options,
    IValidator<CreatePurchaseOrderRequest> orderValidator,
    IValidator<CreateGoodsReceiptRequest> receiptValidator,
    IValidator<CreateSupplierInvoiceRequest> invoiceValidator) : IPurchasingService
{
    public const string SourceModule = "proc";

    private static readonly string[] ExpenseOrAsset = ["Expense", "Asset"];

    public async Task<IReadOnlyList<PurchaseOrderDto>> ListOrdersAsync(string? supplierCode, OrderState? state, CancellationToken cancellationToken) =>
        (await store.ListOrdersAsync(supplierCode?.Trim().ToUpperInvariant(), state, cancellationToken)).Select(o => o.ToDto()).ToList();

    public async Task<Result<PurchaseOrderDto>> GetOrderAsync(Guid id, CancellationToken cancellationToken) =>
        await store.GetOrderAsync(id, false, cancellationToken) is { } o ? o.ToDto() : ProcErrors.OrderNotFound(id);

    public Task<Result<PurchaseOrderDto>> CreateOrderAsync(CreatePurchaseOrderRequest request, CancellationToken cancellationToken) =>
        SaveOrderAsync(null, request, cancellationToken);

    public Task<Result<PurchaseOrderDto>> CorrectOrderAsync(Guid id, CreatePurchaseOrderRequest request, CancellationToken cancellationToken) =>
        SaveOrderAsync(id, request, cancellationToken);

    /// <summary>A new order, or one that waits for approval corrected (<paramref name="correctId"/>): the same checks.</summary>
    private async Task<Result<PurchaseOrderDto>> SaveOrderAsync(Guid? correctId, CreatePurchaseOrderRequest request, CancellationToken cancellationToken)
    {
        var validation = await orderValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return validation.ToError();
        }

        var supplier = await payables.GetSupplierAsync(request.SupplierCode, cancellationToken);
        if (supplier is null)
        {
            return ProcErrors.SupplierNotFound(request.SupplierCode);
        }

        if (!supplier.IsActive)
        {
            return ProcErrors.SupplierInactive(supplier.Code);
        }

        var checkedRefs = await CheckReferencesAsync(request, supplier, cancellationToken);
        if (checkedRefs.IsFailure)
        {
            return checkedRefs.Error;
        }

        return await unitOfWork.InTransactionAsync<PurchaseOrderDto>(async ct =>
        {
            PurchaseOrder? existing = null;
            if (correctId is { } id)
            {
                await unitOfWork.LockAsync<PurchaseOrder>([id], ct);
                existing = await store.GetOrderAsync(id, true, ct);
                if (existing is null)
                {
                    return ProcErrors.OrderNotFound(id);
                }
            }

            var number = existing?.Number ?? $"PO-{await unitOfWork.NextNumberAsync("PO", ct):D6}";
            var created = PurchaseOrder.Create(
                number, supplier.Code, supplier.Name, supplier.CurrencyCode, request.OrderDate, request.ExpectedDate, request.WarehouseCode,
                request.Reference, request.Notes,
                request.Lines.Select(l => new OrderLineInput(l.ItemCode, l.ExpenseAccountCode, l.Description, l.Quantity, l.UnitPrice, l.TaxCode)).ToList(),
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

            order.ApplyApprovalPolicy(approvals, PurchaseOrder.RecordType, currentUser, clock.UtcNow);
            await unitOfWork.SaveChangesAsync(ct);
            return order.ToDto();
        }, cancellationToken);
    }

    public Task<Result<PurchaseOrderDto>> ApproveOrderAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        WithOrderAsync(id, o => o.Approve(currentUser, request?.Remarks, clock.UtcNow, request?.ChangedAt), cancellationToken);

    public Task<Result<PurchaseOrderDto>> RejectOrderAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        WithOrderAsync(id, o => o.Reject(currentUser, request?.Remarks, clock.UtcNow, request?.ChangedAt), cancellationToken);

    public Task<Result<PurchaseOrderDto>> CloseOrderAsync(Guid id, CancellationToken cancellationToken) => WithOrderAsync(id, o => o.Close(), cancellationToken);

    public Task<Result<PurchaseOrderDto>> CancelOrderAsync(Guid id, CancellationToken cancellationToken) => WithOrderAsync(id, o => o.Cancel(), cancellationToken);

    public async Task<IReadOnlyList<GoodsReceiptDto>> ListReceiptsAsync(Guid? orderId, CancellationToken cancellationToken) =>
        (await store.ListReceiptsAsync(orderId, cancellationToken)).Select(r => r.ToDto()).ToList();

    public async Task<Result<GoodsReceiptDto>> GetReceiptAsync(Guid id, CancellationToken cancellationToken) =>
        await store.GetReceiptAsync(id, false, cancellationToken) is { } r ? r.ToDto() : ProcErrors.ReceiptNotFound(id);

    public async Task<Result<GoodsReceiptDto>> CreateReceiptAsync(CreateGoodsReceiptRequest request, CancellationToken cancellationToken)
    {
        var validation = await receiptValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return validation.ToError();
        }

        return await unitOfWork.InTransactionAsync<GoodsReceiptDto>(async ct =>
        {
            await unitOfWork.LockAsync<PurchaseOrder>([request.OrderId], ct);
            var order = await store.GetOrderAsync(request.OrderId, true, ct);
            if (order is null)
            {
                return ProcErrors.OrderNotFound(request.OrderId);
            }

            if (await store.AnyOpenReceiptAsync(order.Id, ct))
            {
                return ProcErrors.ReceiptOpen(order.Number);
            }

            var number = $"GRN-{await unitOfWork.NextNumberAsync("GRN", ct):D6}";
            var created = GoodsReceipt.Create(number, order, request.Date, request.Notes, request.Lines.Select(l => (
                l.LineNo, l.Quantity, (IReadOnlyList<ReceivedBatch>)(l.Batches ?? []).Select(b => new ReceivedBatch(b.Batch ?? string.Empty, b.ExpiryDate, b.Quantity)).ToList())).ToList());
            if (created.IsFailure)
            {
                return created.Error;
            }

            var receipt = created.Value;
            if (request.ShipmentId is { } shipmentId)
            {
                await unitOfWork.LockAsync<Shipment>([shipmentId], ct); // it may be closed at this moment
                var shipment = await shipments.GetAsync(shipmentId, false, ct);
                var with = shipment is null ? ProcErrors.ShipmentNotFound(shipmentId) : receipt.ComesWith(shipment, order);
                if (with.IsFailure)
                {
                    return with.Error;
                }
            }

            var rated = await SetRateAsync(receipt, order, ct); // now: the one who enters it can ask for the rate
            if (rated.IsFailure)
            {
                return rated.Error;
            }

            var receivable = await receiving.CheckAsync(receipt.Date, StockLines(receipt), ct); // now: once approved, nobody can correct a batch
            if (receivable.IsFailure)
            {
                return receivable.Error;
            }

            receipt.ApplyApprovalPolicy(approvals, GoodsReceipt.RecordType, currentUser, clock.UtcNow);
            store.Add(receipt);
            await unitOfWork.SaveChangesAsync(ct);
            var posted = await PostReceiptIfApprovedAsync(receipt, order, ct);
            return posted.IsFailure ? posted.Error : receipt.ToDto();
        }, cancellationToken);
    }

    public Task<Result<GoodsReceiptDto>> ApproveReceiptAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        WithReceiptAsync(id, async (receipt, order, ct) =>
        {
            var approved = receipt.Approve(currentUser, request?.Remarks, clock.UtcNow, request?.ChangedAt);
            return approved.IsFailure ? approved : await PostReceiptIfApprovedAsync(receipt, order, ct);
        }, cancellationToken);

    public Task<Result<GoodsReceiptDto>> RejectReceiptAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        WithReceiptAsync(id, async (receipt, _, ct) =>
        {
            var rejected = receipt.Reject(currentUser, request?.Remarks, clock.UtcNow, request?.ChangedAt);
            if (rejected.IsSuccess)
            {
                await unitOfWork.SaveChangesAsync(ct);
            }

            return rejected;
        }, cancellationToken);

    public async Task<Result<GoodsReceiptDto>> PostReceiptAsync(Guid id, CancellationToken cancellationToken)
    {
        var result = await WithReceiptAsync(id, (receipt, order, ct) =>
            receipt.ReadyToPost ? PostReceiptIfApprovedAsync(receipt, order, ct) : Task.FromResult<Result>(ProcErrors.NotPostable(receipt.Number)), cancellationToken);
        return result is { IsSuccess: true, Value.PostingError: { } reason } ? ProcErrors.PostingFailed(result.Value.Number, reason) : result;
    }

    public async Task<IReadOnlyList<SupplierInvoiceDto>> ListInvoicesAsync(Guid? orderId, CancellationToken cancellationToken) =>
        (await store.ListInvoicesAsync(orderId, cancellationToken)).Select(i => i.ToDto()).ToList();

    public async Task<Result<SupplierInvoiceDto>> GetInvoiceAsync(Guid id, CancellationToken cancellationToken) =>
        await store.GetInvoiceAsync(id, cancellationToken) is { } i ? i.ToDto() : ProcErrors.InvoiceNotFound(id);

    public async Task<Result<SupplierInvoiceDto>> CreateInvoiceAsync(CreateSupplierInvoiceRequest request, CancellationToken cancellationToken)
    {
        var validation = await invoiceValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return validation.ToError();
        }

        return await unitOfWork.InTransactionAsync<SupplierInvoiceDto>(async ct =>
        {
            await unitOfWork.LockAsync<PurchaseOrder>([request.OrderId], ct);
            var order = await store.GetOrderAsync(request.OrderId, true, ct);
            if (order is null)
            {
                return ProcErrors.OrderNotFound(request.OrderId);
            }

            var number = $"PI-{await unitOfWork.NextNumberAsync("PI", ct):D6}";
            var created = SupplierInvoice.Create(number, order, request.SupplierInvoiceNumber, request.InvoiceDate, request.Lines.Select(l => (l.LineNo, l.Quantity, l.UnitPrice)).ToList());
            if (created.IsFailure)
            {
                return created.Error;
            }

            var invoice = created.Value;
            var grni = string.Empty;
            if (invoice.Lines.Any(l => order.Line(l.OrderLineNo).Value.IsStock))
            {
                var account = await chart.GrniAsync(options.CurrentValue, ct);
                if (account.IsFailure)
                {
                    return account.Error;
                }

                grni = account.Value;
            }

            // A bill for this supplier invoice may exist already: ours, if our last save was lost (same PI number,
            // since the number counter rolled back with it), or someone else's (a real duplicate).
            var existing = await payables.FindBillAsync(order.SupplierCode, invoice.SupplierInvoiceNumber, ct);
            if (existing is not null)
            {
                if (existing.Reference != number)
                {
                    return ProcErrors.BillDuplicate(order.SupplierCode, invoice.SupplierInvoiceNumber);
                }

                invoice.LinkBill(existing.InvoiceId, existing.Number, existing.GrossTotal);
            }
            else
            {
                var bill = await payables.CreateBillAsync(
                    new CreateApBillCommand(
                        order.SupplierCode, invoice.SupplierInvoiceNumber, invoice.InvoiceDate, number, $"Purchase order {order.Number}",
                        invoice.BillLines(order, grni, await IsForeignAsync(order, ct), options.CurrentValue.AmountDecimals)
                            .Select(l => new ApBillLineInput(l.Description, l.Account, l.Quantity, l.UnitPrice, l.TaxCode, l.BaseNet)).ToList(),
                        SourceModule),
                    ct);
                if (bill.IsFailure)
                {
                    return bill.Error;
                }

                invoice.LinkBill(bill.Value.InvoiceId, bill.Value.Number, bill.Value.GrossTotal);
            }

            var invoiced = order.Invoice(invoice.Quantities(), options.CurrentValue.AmountDecimals);
            if (invoiced.IsFailure)
            {
                return invoiced.Error;
            }

            store.Add(invoice);
            await unitOfWork.SaveChangesAsync(ct);
            return invoice.ToDto();
        }, cancellationToken);
    }

    private static List<ReceiveStockLine> StockLines(GoodsReceipt receipt) =>
        receipt.Lines.Where(l => l.ItemCode is not null).Select(l => new ReceiveStockLine(
            l.ItemCode!, l.Quantity, receipt.UnitCost(l), l.Batches.Select(b => new ReceivedBatch(b.Code, b.ExpiryDate, b.Quantity)).ToList())).ToList();

    private async Task<bool> IsForeignAsync(PurchaseOrder order, CancellationToken ct) =>
        await payables.GetSupplierAsync(order.SupplierCode, ct) is { IsBaseCurrency: false };

    /// <summary>Stock is kept in the base currency: foreign goods come in at the rate of the day of the receipt.</summary>
    private async Task<Result> SetRateAsync(GoodsReceipt receipt, PurchaseOrder order, CancellationToken ct)
    {
        if (!receipt.HasStock || !await IsForeignAsync(order, ct))
        {
            return Result.Success();
        }

        var conversion = await exchange.ConvertToBaseAsync(order.CurrencyCode, 1m, receipt.Date, ct);
        if (conversion.IsFailure)
        {
            return conversion.Error;
        }

        receipt.SetRate(conversion.Value.Rate, conversion.Value.RateDate);
        return Result.Success();
    }

    private async Task<Result> RefuseAsync(GoodsReceipt receipt, string reason, CancellationToken ct)
    {
        receipt.MarkPostingFailed(reason);
        await unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }

    private async Task<Result> PostReceiptIfApprovedAsync(GoodsReceipt receipt, PurchaseOrder order, CancellationToken ct)
    {
        if (!receipt.ReadyToPost)
        {
            return Result.Success();
        }

        var fits = order.CanReceive(receipt.Quantities());
        if (fits.IsFailure)
        {
            return fits;
        }

        string? stockNumber = null;
        if (receipt.HasStock)
        {
            var grni = await chart.GrniAsync(options.CurrentValue, ct);
            if (grni.IsFailure)
            {
                return grni.Error;
            }

            var rated = await SetRateAsync(receipt, order, ct);
            if (rated.IsFailure)
            {
                return await RefuseAsync(receipt, rated.Error.Message, ct);
            }

            var received = await receiving.ReceiveAsync(
                new ReceiveStockCommand(
                    receipt.SourceKey, SourceModule, receipt.VerifiedBy ?? currentUser.UserName ?? "system", receipt.Date, receipt.WarehouseCode!, grni.Value,
                    receipt.Number, StockLines(receipt), order.SupplierName),
                ct);
            var refusal = received.IsFailure ? received.Error.Message : received.Value.Posted ? null : received.Value.PostingError ?? "not posted";
            if (refusal is not null)
            {
                return await RefuseAsync(receipt, refusal, ct);
            }

            stockNumber = received.Value.Number;
        }

        var decimals = options.CurrentValue.AmountDecimals;
        var applied = order.Receive(receipt.Quantities(), receipt.Lines.ToDictionary(l => l.OrderLineNo, l => receipt.ForeignValue(l.OrderLineNo, l.Quantity, decimals) ?? 0m));
        if (applied.IsFailure)
        {
            return applied;
        }

        receipt.MarkPosted(stockNumber, clock.UtcNow);
        await unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }

    private async Task<Result> CheckReferencesAsync(CreatePurchaseOrderRequest request, SupplierInfo supplier, CancellationToken ct)
    {
        var itemCodes = request.Lines.Where(l => !string.IsNullOrWhiteSpace(l.ItemCode)).Select(l => l.ItemCode!.Trim().ToUpperInvariant()).Distinct().ToList();
        if (itemCodes.Count > 0)
        {
            var found = (await catalog.GetItemsAsync(itemCodes, ct)).ToDictionary(i => i.Code);
            foreach (var code in itemCodes)
            {
                if (!found.TryGetValue(code, out var item))
                {
                    return ProcErrors.ItemNotFound(code);
                }

                if (!item.IsActive)
                {
                    return ProcErrors.ItemInactive(code);
                }
            }

            if (string.IsNullOrWhiteSpace(request.WarehouseCode) || await catalog.GetWarehouseAsync(request.WarehouseCode, ct) is not { IsActive: true })
            {
                return string.IsNullOrWhiteSpace(request.WarehouseCode) ? ProcErrors.WarehouseRequired : ProcErrors.WarehouseNotFound(request.WarehouseCode);
            }
        }

        var accounts = request.Lines.Where(l => string.IsNullOrWhiteSpace(l.ItemCode) && !string.IsNullOrWhiteSpace(l.ExpenseAccountCode))
            .Select(l => (l.ExpenseAccountCode!.Trim(), ExpenseOrAsset)).Distinct().ToList();
        if (accounts.Count > 0)
        {
            var checkedAccounts = await chart.CheckAsync(accounts, ct);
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

    private Task<Result<PurchaseOrderDto>> WithOrderAsync(Guid id, Func<PurchaseOrder, Result> change, CancellationToken cancellationToken) =>
        unitOfWork.InTransactionAsync<PurchaseOrderDto>(async ct =>
        {
            await unitOfWork.LockAsync<PurchaseOrder>([id], ct);
            var order = await store.GetOrderAsync(id, true, ct);
            if (order is null)
            {
                return ProcErrors.OrderNotFound(id);
            }

            var done = change(order);
            if (done.IsFailure)
            {
                return done.Error;
            }

            await unitOfWork.SaveChangesAsync(ct);
            return order.ToDto();
        }, cancellationToken);

    private Task<Result<GoodsReceiptDto>> WithReceiptAsync(Guid id, Func<GoodsReceipt, PurchaseOrder, CancellationToken, Task<Result>> work, CancellationToken cancellationToken) =>
        unitOfWork.InTransactionAsync<GoodsReceiptDto>(async ct =>
        {
            var found = await store.GetReceiptAsync(id, false, ct);
            if (found is null)
            {
                return ProcErrors.ReceiptNotFound(id);
            }

            // Same lock order as creating a receipt or an invoice: order first, then receipt.
            await unitOfWork.LockAsync<PurchaseOrder>([found.OrderId], ct);
            await unitOfWork.LockAsync<GoodsReceipt>([id], ct);
            var receipt = await store.GetReceiptAsync(id, true, ct);
            var order = await store.GetOrderAsync(found.OrderId, true, ct);
            if (receipt is null || order is null)
            {
                return ProcErrors.ReceiptNotFound(id);
            }

            var done = await work(receipt, order, ct);
            return done.IsFailure ? done.Error : receipt.ToDto();
        }, cancellationToken);
}
