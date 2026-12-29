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
/// Goods taken back: a credit note through <see cref="ITradeNoteBooking"/> and stock back through <see cref="IStockTakeBack"/>. Both find
/// what they already did by the return's own number or key, so booking again after a refusal or a lost save does nothing twice.
/// </summary>
public sealed class SalesReturnService(
    ISalesRepository sales,
    ISalesReturnRepository returns,
    ITradeNoteBooking notes,
    IStockTakeBack stock,
    IChartOfAccounts chart,
    ISalesUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IClock clock,
    IApprovalPolicy approvals,
    IOptionsMonitor<SalesOptions> options,
    IValidator<CreateSalesReturnRequest> validator) : ISalesReturnService
{
    public async Task<IReadOnlyList<SalesReturnDto>> ListAsync(Guid? orderId, CancellationToken cancellationToken) =>
        (await returns.ListAsync(orderId, cancellationToken)).Select(r => r.ToDto()).ToList();

    public async Task<Result<SalesReturnDto>> GetAsync(Guid id, CancellationToken cancellationToken) =>
        await returns.GetAsync(id, false, cancellationToken) is { } r ? r.ToDto() : SalesErrors.ReturnNotFound(id);

    public async Task<Result<SalesReturnDto>> CreateAsync(CreateSalesReturnRequest request, CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return validation.ToError();
        }

        var delivery = await sales.GetDeliveryAsync(request.DeliveryId, false, cancellationToken);
        if (delivery is null)
        {
            return SalesErrors.DeliveryNotFound(request.DeliveryId);
        }

        return await unitOfWork.InTransactionAsync<SalesReturnDto>(async ct =>
        {
            await unitOfWork.LockAsync<SalesOrder>([delivery.OrderId], ct);
            var order = await sales.GetOrderAsync(delivery.OrderId, true, ct);
            var invoice = request.InvoiceId is { } invoiceId ? await sales.GetInvoiceAsync(invoiceId, ct) : null;
            if (order is null || (request.InvoiceId is not null && invoice?.OrderId != order.Id))
            {
                return order is null ? SalesErrors.OrderNotFound(delivery.OrderId) : SalesErrors.InvoiceNotFound(request.InvoiceId!.Value);
            }

            var earlier = await returns.ListAsync(order.Id, ct);
            if (earlier.Any(r => !r.IsPosted && r.Status != ApprovalStatus.Rejected))
            {
                return SalesErrors.ReturnOpen(order.Number);
            }

            var number = $"SRT-{await unitOfWork.NextNumberAsync("SRT", ct):D6}";
            var created = SalesReturn.Create(
                number, order, delivery, invoice, request.Date, request.Reason,
                request.Lines.Select(l => new ReturnLineInput(l.LineNo, l.Quantity, l.ToStock)).ToList(), Posted(earlier));
            if (created.IsFailure)
            {
                return created.Error;
            }

            var back = created.Value;
            back.ApplyApprovalPolicy(approvals, SalesReturn.RecordType, currentUser, clock.UtcNow);
            returns.Add(back);
            await unitOfWork.SaveChangesAsync(ct);
            var posted = await PostIfApprovedAsync(back, order, ct);
            return posted.IsFailure ? posted.Error : back.ToDto();
        }, cancellationToken);
    }

    public Task<Result<SalesReturnDto>> ApproveAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        WithReturnAsync(id, async (back, order, ct) =>
        {
            var approved = back.Approve(currentUser, request?.Remarks, clock.UtcNow, request?.ChangedAt);
            return approved.IsFailure ? approved : await PostIfApprovedAsync(back, order, ct);
        }, cancellationToken);

    public Task<Result<SalesReturnDto>> RejectAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        WithReturnAsync(id, async (back, _, ct) =>
        {
            var rejected = back.Reject(currentUser, request?.Remarks, clock.UtcNow, request?.ChangedAt);
            if (rejected.IsSuccess)
            {
                await unitOfWork.SaveChangesAsync(ct);
            }

            return rejected;
        }, cancellationToken);

    public async Task<Result<SalesReturnDto>> PostAsync(Guid id, CancellationToken cancellationToken)
    {
        var result = await WithReturnAsync(id, (back, order, ct) =>
            back.ReadyToPost ? PostIfApprovedAsync(back, order, ct) : Task.FromResult<Result>(SalesErrors.NotPostable(back.Number)), cancellationToken);
        return result is { IsSuccess: true, Value.PostingError: { } reason } ? SalesErrors.ReturnPostingFailed(result.Value.Number, reason) : result;
    }

    private async Task<Result> PostIfApprovedAsync(SalesReturn back, SalesOrder order, CancellationToken ct)
    {
        if (!back.ReadyToPost)
        {
            return Result.Success();
        }

        var delivery = await sales.GetDeliveryAsync(back.DeliveryId, false, ct);
        var invoice = back.InvoiceId is { } invoiceId ? await sales.GetInvoiceAsync(invoiceId, ct) : null;
        var fits = back.Fits(order, delivery!, invoice, Posted(await returns.ListAsync(order.Id, ct)));
        if (fits.IsFailure)
        {
            return fits;
        }

        // The credit note first: it is what can be refused for good reasons (the invoice waits for approval), before any goods are counted in.
        var booked = await BookAsync(back, order, delivery!, invoice, ct);
        if (booked.IsFailure)
        {
            back.MarkPostingFailed(booked.Error.Message);
            await unitOfWork.SaveChangesAsync(ct);
            return Result.Success();
        }

        if (invoice is null)
        {
            order.TakeBack(back.Lines.Select(l => (l.OrderLineNo, l.Quantity)));
        }

        back.MarkPosted(booked.Value.StockNumber, clock.UtcNow);
        await unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }

    private async Task<Result<Booked>> BookAsync(SalesReturn back, SalesOrder order, Delivery delivery, SalesInvoice? invoice, CancellationToken ct)
    {
        var stockLines = back.Lines.Where(l => l.ToStock).ToList();
        var costOfSales = stockLines.Count == 0 ? string.Empty : await chart.CostOfSalesAsync(options.CurrentValue, ct);
        if (costOfSales.IsFailure)
        {
            return costOfSales.Error;
        }

        if (invoice is not null && back.Lines.Any(l => l.UnitPrice > 0)) // nothing to credit on what was free
        {
            var lines = back.Lines.Where(l => l.UnitPrice > 0).Select(l =>
            {
                var line = order.Line(l.OrderLineNo).Value;
                return new ArInvoiceLineInput($"{order.Number}/{line.LineNo} {line.Description}", line.IncomeAccountCode, l.Quantity, l.UnitPrice, line.TaxCode);
            }).ToList();
            var note = await notes.CreditInvoiceAsync(
                new CreditInvoiceCommand(order.CustomerCode, invoice.ArInvoiceId, back.Date, back.Number, back.Reason, lines, SellingService.SourceModule), ct);
            if (note.IsFailure)
            {
                return note.Error;
            }

            back.LinkCreditNote(note.Value.NoteId, note.Value.Number);
        }

        if (stockLines.Count == 0)
        {
            return new Booked(null);
        }

        var received = await stock.TakeBackAsync(
            new TakeBackStockCommand(
                back.SourceKey, delivery.SourceKey, SellingService.SourceModule, back.VerifiedBy ?? currentUser.UserName ?? "system", back.Date, costOfSales.Value,
                back.Number, stockLines.Select(l => new IssueStockLine(l.ItemCode!, l.Quantity)).ToList()),
            ct);
        if (received.IsFailure)
        {
            return received.Error;
        }

        return received.Value.Posted ? new Booked(received.Value.Number) : SalesErrors.ReturnPostingFailed(back.Number, received.Value.PostingError ?? "not posted");
    }

    private sealed record Booked(string? StockNumber);

    private static List<SalesReturn> Posted(IEnumerable<SalesReturn> all) => all.Where(r => r.IsPosted).ToList();

    private Task<Result<SalesReturnDto>> WithReturnAsync(Guid id, Func<SalesReturn, SalesOrder, CancellationToken, Task<Result>> work, CancellationToken cancellationToken) =>
        unitOfWork.InTransactionAsync<SalesReturnDto>(async ct =>
        {
            var found = await returns.GetAsync(id, false, ct);
            if (found is null)
            {
                return SalesErrors.ReturnNotFound(id);
            }

            // Order first, like everything else that changes what was delivered or invoiced.
            await unitOfWork.LockAsync<SalesOrder>([found.OrderId], ct);
            await unitOfWork.LockAsync<SalesReturn>([id], ct);
            var back = await returns.GetAsync(id, true, ct);
            var order = await sales.GetOrderAsync(found.OrderId, true, ct);
            if (back is null || order is null)
            {
                return SalesErrors.ReturnNotFound(id);
            }

            var done = await work(back, order, ct);
            return done.IsFailure ? done.Error : back.ToDto();
        }, cancellationToken);
}
