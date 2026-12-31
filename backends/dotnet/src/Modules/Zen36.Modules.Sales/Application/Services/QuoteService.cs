using FluentValidation;
using Microsoft.Extensions.Options;
using Zen36.Modules.Ledger.Contracts;
using Zen36.Modules.Sales.Application.Dtos;
using Zen36.Modules.Sales.Application.Interfaces;
using Zen36.Modules.Sales.Application.Validators;
using Zen36.Modules.Sales.Domain;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;
using Zen36.SharedKernel.Notifications;

namespace Zen36.Modules.Sales.Application.Services;

/// <summary>Quotes up to the customer's answer; the order made from one is entered through <see cref="SellingService"/>.</summary>
// Not yet: versions of a quote (copy it), alternatives in one quote, acceptance by the customer on-line, quotes from a CRM opportunity.
public sealed class QuoteService(
    IQuoteRepository store, IPriceService prices, SaleLineChecks checks, SaleOffers offers, IReceivablesService receivables, ITaxService taxes, IExchangeRateService rates, ISalesUnitOfWork unitOfWork,
    ICurrentUser currentUser, IClock clock, IApprovalPolicy approvals, IOptionsMonitor<SalesOptions> options, IValidator<CreateSalesQuoteRequest> validator) : IQuoteService
{
    public async Task<IReadOnlyList<SalesQuoteDto>> ListAsync(QuoteOutcome? outcome, CancellationToken cancellationToken) =>
        (await store.ListAsync(outcome, cancellationToken)).Select(q => q.ToDto()).ToList();

    public async Task<Result<SalesQuoteDto>> GetAsync(Guid id, CancellationToken cancellationToken) =>
        await store.GetAsync(id, false, cancellationToken) is { } q ? q.ToDto() : SalesErrors.QuoteNotFound(id);

    public Task<Result<SalesQuoteDto>> CreateAsync(CreateSalesQuoteRequest request, CancellationToken cancellationToken) => SaveAsync(null, request, cancellationToken);

    public Task<Result<SalesQuoteDto>> CorrectAsync(Guid id, CreateSalesQuoteRequest request, CancellationToken cancellationToken) => SaveAsync(id, request, cancellationToken);

    private async Task<Result<SalesQuoteDto>> SaveAsync(Guid? correctId, CreateSalesQuoteRequest request, CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return validation.ToError();
        }

        var to = await WhoAsync(request, cancellationToken);
        if (to.IsFailure)
        {
            return to.Error;
        }

        var (code, name, currency) = to.Value;
        var checkedRefs = await checks.CheckAsync(request.Lines, cancellationToken);
        if (checkedRefs.IsFailure)
        {
            return checkedRefs.Error;
        }

        var agreed = await prices.ForAsync(code, currency, request.QuoteDate, cancellationToken);
        IReadOnlyList<OrderLineInput> lines = SaleLineChecks.Inputs(request.Lines, agreed);
        if (request.WithOffers)
        {
            lines = await offers.TakeOffAsync(lines, currency, request.QuoteDate, cancellationToken);
        }

        return await unitOfWork.InTransactionAsync<SalesQuoteDto>(async ct =>
        {
            SalesQuote? existing = null;
            if (correctId is { } id)
            {
                await unitOfWork.LockAsync<SalesQuote>([id], ct);
                existing = await store.GetAsync(id, true, ct);
                if (existing is null)
                {
                    return SalesErrors.QuoteNotFound(id);
                }
            }

            var number = existing?.Number ?? $"QUO-{await unitOfWork.NextNumberAsync("QUO", ct):D6}";
            var created = SalesQuote.Create(
                number, code, name, currency, request.QuoteDate, request.ValidUntil, request.Reference, request.Notes, lines,
                options.CurrentValue.AmountDecimals);
            if (created.IsFailure)
            {
                return created.Error;
            }

            var taxed = await TaxAsync(created.Value, ct);
            if (taxed.IsFailure)
            {
                return taxed.Error;
            }

            var quote = existing ?? created.Value;
            if (existing is null)
            {
                store.Add(quote);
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

            quote.ApplyApprovalPolicy(approvals, SalesQuote.RecordType, currentUser, clock.UtcNow);
            await unitOfWork.SaveChangesAsync(ct);
            return quote.ToDto();
        }, cancellationToken);
    }

    /// <summary>A customer we have, or a name and a currency we know a rate of.</summary>
    private async Task<Result<(string? Code, string? Name, string Currency)>> WhoAsync(CreateSalesQuoteRequest request, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(request.CustomerCode))
        {
            return await receivables.GetCustomerAsync(request.CustomerCode, ct) switch
            {
                null => SalesErrors.CustomerNotFound(request.CustomerCode),
                { IsActive: false } c => SalesErrors.CustomerInactive(c.Code),
                { } c => (c.Code, c.Name, c.CurrencyCode),
            };
        }

        var currency = (request.CurrencyCode ?? string.Empty).Trim().ToUpperInvariant();
        if (currency.Length != 3)
        {
            return SalesErrors.QuoteNeedsName;
        }

        var known = await rates.ConvertToBaseAsync(currency, 1m, request.QuoteDate, ct);
        return known.IsFailure ? known.Error : (null, request.CustomerName, currency);
    }

    private async Task<Result> TaxAsync(SalesQuote quote, CancellationToken ct)
    {
        var amounts = new List<decimal>();
        foreach (var line in quote.Lines)
        {
            if (line.TaxCode is null)
            {
                amounts.Add(0);
                continue;
            }

            var tax = await taxes.CalculateAsync(line.TaxCode, line.Net, inclusive: false, ct);
            if (tax.IsFailure)
            {
                return tax.Error;
            }

            amounts.Add(tax.Value.Tax);
        }

        quote.SetTax(amounts);
        return Result.Success();
    }

    public Task<Result<SalesQuoteDto>> ApproveAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        WithAsync(id, q => q.Approve(currentUser, request?.Remarks, clock.UtcNow, request?.ChangedAt), cancellationToken);

    public Task<Result<SalesQuoteDto>> RejectAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        WithAsync(id, q => q.Reject(currentUser, request?.Remarks, clock.UtcNow, request?.ChangedAt), cancellationToken);

    public Task<Result<SalesQuoteDto>> DeclineAsync(Guid id, DeclineQuoteRequest request, CancellationToken cancellationToken) =>
        WithAsync(id, q => q.Decline(request.Reason), cancellationToken);

    public Task<Result<SalesQuoteDto>> ExtendAsync(Guid id, ExtendQuoteRequest request, CancellationToken cancellationToken) =>
        WithAsync(id, q => q.Extend(request.ValidUntil, clock.Today), cancellationToken);

    private Task<Result<SalesQuoteDto>> WithAsync(Guid id, Func<SalesQuote, Result> change, CancellationToken cancellationToken) =>
        unitOfWork.InTransactionAsync<SalesQuoteDto>(async ct =>
        {
            await unitOfWork.LockAsync<SalesQuote>([id], ct);
            if (await store.GetAsync(id, true, ct) is not { } quote)
            {
                return SalesErrors.QuoteNotFound(id);
            }

            var done = change(quote);
            if (done.IsFailure)
            {
                return done.Error;
            }

            await unitOfWork.SaveChangesAsync(ct);
            return quote.ToDto();
        }, cancellationToken);
}

/// <summary>Quotes without an answer that end in a few days, for whoever made them.</summary>
public sealed class QuoteReminders(IQuoteRepository store) : IReminderSource
{
    private const int DaysBefore = 3;

    public async Task<IReadOnlyList<Reminder>> DueAsync(DateOnly today, CancellationToken cancellationToken) =>
        (await store.ListEndingAsync(today, today.AddDays(DaysBefore), cancellationToken))
            .Select(q => new Reminder("sales.quote", $"{q.Id} {q.ValidUntil:yyyyMMdd}", q.Number, q.CustomerName, q.ValidUntil, $"/sales/quotes/{q.Id}", "sales.orders.edit", q.CreatedBy)).ToList();
}
