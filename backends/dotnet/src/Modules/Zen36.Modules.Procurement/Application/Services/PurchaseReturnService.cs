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
/// Goods sent back: stock out through <see cref="IStockSendBack"/> and a debit note through <see cref="ITradeNoteBooking"/>. Both find what
/// they already did by the return's own number or key, so booking again after a refusal or a lost save does nothing twice.
/// </summary>
public sealed class PurchaseReturnService(
    IProcRepository store,
    IPurchaseReturnRepository returns,
    ITradeNoteBooking notes,
    IPayablesService payables,
    IStockSendBack stock,
    IChartOfAccounts chart,
    IProcUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IClock clock,
    IApprovalPolicy approvals,
    IOptionsMonitor<ProcurementOptions> options,
    IValidator<CreatePurchaseReturnRequest> validator) : IPurchaseReturnService
{
    public async Task<IReadOnlyList<PurchaseReturnDto>> ListAsync(Guid? orderId, CancellationToken cancellationToken) =>
        (await returns.ListAsync(orderId, cancellationToken)).Select(r => r.ToDto()).ToList();

    public async Task<Result<PurchaseReturnDto>> GetAsync(Guid id, CancellationToken cancellationToken) =>
        await returns.GetAsync(id, false, cancellationToken) is { } r ? r.ToDto() : ProcErrors.ReturnNotFound(id);

    public async Task<Result<PurchaseReturnDto>> CreateAsync(CreatePurchaseReturnRequest request, CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return validation.ToError();
        }

        var receipt = await store.GetReceiptAsync(request.ReceiptId, false, cancellationToken);
        if (receipt is null)
        {
            return ProcErrors.ReceiptNotFound(request.ReceiptId);
        }

        return await unitOfWork.InTransactionAsync<PurchaseReturnDto>(async ct =>
        {
            await unitOfWork.LockAsync<PurchaseOrder>([receipt.OrderId], ct);
            var order = await store.GetOrderAsync(receipt.OrderId, true, ct);
            var invoice = request.InvoiceId is { } invoiceId ? await store.GetInvoiceAsync(invoiceId, ct) : null;
            if (order is null || (request.InvoiceId is not null && invoice?.OrderId != order.Id))
            {
                return order is null ? ProcErrors.OrderNotFound(receipt.OrderId) : ProcErrors.InvoiceNotFound(request.InvoiceId!.Value);
            }

            var earlier = await returns.ListAsync(order.Id, ct);
            if (earlier.Any(r => !r.IsPosted && r.Status != ApprovalStatus.Rejected))
            {
                return ProcErrors.ReturnOpen(order.Number);
            }

            var number = $"PRT-{await unitOfWork.NextNumberAsync("PRT", ct):D6}";
            var created = PurchaseReturn.Create(
                number, order, receipt, invoice, request.Date, request.Reason,
                request.Lines.Select(l => new ReturnLineInput(l.LineNo, l.Quantity)).ToList(), Posted(earlier));
            if (created.IsFailure)
            {
                return created.Error;
            }

            var back = created.Value;
            back.ApplyApprovalPolicy(approvals, PurchaseReturn.RecordType, currentUser, clock.UtcNow);
            returns.Add(back);
            await unitOfWork.SaveChangesAsync(ct);
            var posted = await PostIfApprovedAsync(back, order, ct);
            return posted.IsFailure ? posted.Error : back.ToDto();
        }, cancellationToken);
    }

    public Task<Result<PurchaseReturnDto>> ApproveAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        WithReturnAsync(id, async (back, order, ct) =>
        {
            var approved = back.Approve(currentUser, request?.Remarks, clock.UtcNow, request?.ChangedAt);
            return approved.IsFailure ? approved : await PostIfApprovedAsync(back, order, ct);
        }, cancellationToken);

    public Task<Result<PurchaseReturnDto>> RejectAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        WithReturnAsync(id, async (back, _, ct) =>
        {
            var rejected = back.Reject(currentUser, request?.Remarks, clock.UtcNow, request?.ChangedAt);
            if (rejected.IsSuccess)
            {
                await unitOfWork.SaveChangesAsync(ct);
            }

            return rejected;
        }, cancellationToken);

    public async Task<Result<PurchaseReturnDto>> PostAsync(Guid id, CancellationToken cancellationToken)
    {
        var result = await WithReturnAsync(id, (back, order, ct) =>
            back.ReadyToPost ? PostIfApprovedAsync(back, order, ct) : Task.FromResult<Result>(ProcErrors.NotPostable(back.Number)), cancellationToken);
        return result is { IsSuccess: true, Value.PostingError: { } reason } ? ProcErrors.ReturnPostingFailed(result.Value.Number, reason) : result;
    }

    private async Task<Result> PostIfApprovedAsync(PurchaseReturn back, PurchaseOrder order, CancellationToken ct)
    {
        if (!back.ReadyToPost)
        {
            return Result.Success();
        }

        var receipt = await store.GetReceiptAsync(back.ReceiptId, false, ct);
        var invoice = back.InvoiceId is { } invoiceId ? await store.GetInvoiceAsync(invoiceId, ct) : null;
        var fits = back.Fits(order, receipt!, invoice, Posted(await returns.ListAsync(order.Id, ct)));
        if (fits.IsFailure)
        {
            return fits;
        }

        var booked = await BookAsync(back, order, receipt!, invoice, ct);
        if (booked.IsFailure)
        {
            back.MarkPostingFailed(booked.Error.Message);
            await unitOfWork.SaveChangesAsync(ct);
            return Result.Success();
        }

        if (invoice is null)
        {
            order.SendBack(back.Lines.Select(l => (l.OrderLineNo, l.Quantity, receipt!.ForeignValue(l.OrderLineNo, l.Quantity, options.CurrentValue.AmountDecimals) ?? 0m)));
        }

        back.MarkPosted(booked.Value.StockNumber, clock.UtcNow);
        await unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }

    private async Task<Result<Booked>> BookAsync(PurchaseReturn back, PurchaseOrder order, GoodsReceipt receipt, SupplierInvoice? invoice, CancellationToken ct)
    {
        // First what can be refused for good reasons, before any goods are counted out.
        if (invoice is not null && await payables.FindBillAsync(order.SupplierCode, invoice.SupplierInvoiceNumber, ct) is not { Posted: true })
        {
            return ProcErrors.BillNotPosted(invoice.BillNumber);
        }

        var stockLines = back.Lines.Where(l => l.ItemCode is not null).ToList();
        var grni = string.Empty;
        string? stockNumber = null;
        if (stockLines.Count > 0)
        {
            var account = await chart.GrniAsync(options.CurrentValue, ct);
            if (account.IsFailure)
            {
                return account.Error;
            }

            grni = account.Value;
            var sent = await stock.SendBackAsync(
                new SendBackStockCommand(
                    back.SourceKey, receipt.SourceKey, PurchasingService.SourceModule, back.VerifiedBy ?? currentUser.UserName ?? "system", back.Date, grni,
                    back.Number, stockLines.Select(l => new IssueStockLine(l.ItemCode!, l.Quantity)).ToList()),
                ct);
            if (sent.IsFailure)
            {
                return sent.Error;
            }

            if (!sent.Value.Posted)
            {
                return Error.Rule("proc.stock_refused", sent.Value.PostingError ?? "not posted");
            }

            stockNumber = sent.Value.Number;
        }

        if (invoice is not null && back.Lines.Any(l => l.UnitPrice > 0)) // nothing to debit on what was free
        {
            var lines = back.Lines.Where(l => l.UnitPrice > 0).Select(l =>
            {
                var line = order.Line(l.OrderLineNo).Value;
                return new ApBillLineInput($"{order.Number}/{line.LineNo} {line.Description}", line.IsStock ? grni : line.ExpenseAccountCode!, l.Quantity, l.UnitPrice, line.TaxCode,
                    receipt.ForeignValue(l.OrderLineNo, l.Quantity, options.CurrentValue.AmountDecimals)); // what the stock gave back to that account
            }).ToList();
            var note = await notes.DebitBillAsync(
                new DebitBillCommand(order.SupplierCode, invoice.BillId, back.Date, back.Number, back.Reason, lines, PurchasingService.SourceModule), ct);
            if (note.IsFailure)
            {
                return note.Error;
            }

            back.LinkDebitNote(note.Value.NoteId, note.Value.Number);
        }

        return new Booked(stockNumber);
    }

    private sealed record Booked(string? StockNumber);

    private static List<PurchaseReturn> Posted(IEnumerable<PurchaseReturn> all) => all.Where(r => r.IsPosted).ToList();

    private Task<Result<PurchaseReturnDto>> WithReturnAsync(Guid id, Func<PurchaseReturn, PurchaseOrder, CancellationToken, Task<Result>> work, CancellationToken cancellationToken) =>
        unitOfWork.InTransactionAsync<PurchaseReturnDto>(async ct =>
        {
            var found = await returns.GetAsync(id, false, ct);
            if (found is null)
            {
                return ProcErrors.ReturnNotFound(id);
            }

            // Order first, like everything else that changes what was received or invoiced.
            await unitOfWork.LockAsync<PurchaseOrder>([found.OrderId], ct);
            await unitOfWork.LockAsync<PurchaseReturn>([id], ct);
            var back = await returns.GetAsync(id, true, ct);
            var order = await store.GetOrderAsync(found.OrderId, true, ct);
            if (back is null || order is null)
            {
                return ProcErrors.ReturnNotFound(id);
            }

            var done = await work(back, order, ct);
            return done.IsFailure ? done.Error : back.ToDto();
        }, cancellationToken);
}
