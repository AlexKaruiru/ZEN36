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
// returns to supplier, landed cost, budget commitments.
// TODO(auth): approve/reject should also need a permission once roles exist.
public sealed class PurchasingService(
    IProcRepository store,
    IPayablesService payables,
    IInventoryCatalog catalog,
    IStockReceiving receiving,
    IChartOfAccounts chart,
    ITaxService taxes,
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
    private static readonly string[] Liability = ["Liability"];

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
            var created = GoodsReceipt.Create(number, order, request.Date, request.Notes, request.Lines.Select(l => (l.LineNo, l.Quantity)).ToList());
            if (created.IsFailure)
            {
                return created.Error;
            }

            var receipt = created.Value;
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
                var account = await GrniAccountAsync(ct);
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
                        invoice.BillLines(order, grni).Select(l => new ApBillLineInput(l.Description, l.Account, l.Quantity, l.UnitPrice, l.TaxCode)).ToList(),
                        SourceModule),
                    ct);
                if (bill.IsFailure)
                {
                    return bill.Error;
                }

                invoice.LinkBill(bill.Value.InvoiceId, bill.Value.Number, bill.Value.GrossTotal);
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
            var grni = await GrniAccountAsync(ct);
            if (grni.IsFailure)
            {
                return grni.Error;
            }

            var received = await receiving.ReceiveAsync(
                new ReceiveStockCommand(
                    receipt.SourceKey, SourceModule, receipt.VerifiedBy ?? currentUser.UserName ?? "system", receipt.Date, receipt.WarehouseCode!, grni.Value,
                    receipt.Number, receipt.Lines.Where(l => l.ItemCode is not null).Select(l => new ReceiveStockLine(l.ItemCode!, l.Quantity, l.UnitPrice)).ToList()),
                ct);
            var refusal = received.IsFailure ? received.Error.Message : received.Value.Posted ? null : received.Value.PostingError ?? "not posted";
            if (refusal is not null)
            {
                receipt.MarkPostingFailed(refusal);
                await unitOfWork.SaveChangesAsync(ct);
                return Result.Success();
            }

            stockNumber = received.Value.Number;
        }

        var applied = order.Receive(receipt.Quantities());
        if (applied.IsFailure)
        {
            return applied;
        }

        receipt.MarkPosted(stockNumber, clock.UtcNow);
        await unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }

    private async Task<Result<string>> GrniAccountAsync(CancellationToken ct)
    {
        var code = options.CurrentValue.GoodsReceivedNotInvoicedAccountCode?.Trim();
        if (string.IsNullOrEmpty(code))
        {
            return ProcErrors.GrniAccountNotSet;
        }

        var account = await CheckAccountsAsync([(code, Liability)], ct);
        return account.IsFailure ? account.Error : code;
    }

    private async Task<Result> CheckReferencesAsync(CreatePurchaseOrderRequest request, SupplierInfo supplier, CancellationToken ct)
    {
        var itemCodes = request.Lines.Where(l => !string.IsNullOrWhiteSpace(l.ItemCode)).Select(l => l.ItemCode!.Trim().ToUpperInvariant()).Distinct().ToList();
        if (itemCodes.Count > 0)
        {
            if (!supplier.IsBaseCurrency)
            {
                return ProcErrors.StockNeedsBaseCurrency(supplier.Code);
            }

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
                return ProcErrors.AccountNotFound(code);
            }

            if (!account.IsActive)
            {
                return ProcErrors.AccountInactive(code);
            }

            if (!types.Contains(account.Type))
            {
                return ProcErrors.AccountWrongType(code, string.Join(" or ", types));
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
