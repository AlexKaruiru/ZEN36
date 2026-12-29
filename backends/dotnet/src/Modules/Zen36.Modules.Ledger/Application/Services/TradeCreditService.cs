using FluentValidation;
using Microsoft.Extensions.Options;
using Zen36.Modules.Ledger.Application.Dtos;
using Zen36.Modules.Ledger.Application.Interfaces;
using Zen36.Modules.Ledger.Application.Validators;
using Zen36.Modules.Ledger.Contracts;
using Zen36.Modules.Ledger.Domain;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Ledger.Application.Services;

/// <summary>What happens with credit left over from a receipt, payment or note: used for other invoices or bills, or refunded.</summary>
public sealed class TradeCreditService(
    ITradeCreditRepository store,
    ICurrencyRepository currencies,
    IAccountRepository accounts,
    IDocumentNumbers numbers,
    IExchangeRateService exchange,
    IPostingService posting,
    ILedgerUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IClock clock,
    IApprovalPolicy approvals,
    IOptionsMonitor<LedgerOptions> options,
    IValidator<UseCreditRequest> useValidator,
    IValidator<SaveRefundRequest> refundValidator) : ITradeCreditService
{
    public async Task<IReadOnlyList<OpenCreditDto>> ListOpenAsync(TradeSide side, string? partyCode, CancellationToken cancellationToken) =>
        [.. (await store.ListOpenAsync(side, partyCode?.Trim().ToUpperInvariant(), cancellationToken)).Select(s => s.ToOpenCredit())];

    public async Task<IReadOnlyList<CreditUseDto>> ListUsesAsync(TradeSide side, string? partyCode, Guid? recordId, CancellationToken cancellationToken) =>
        [.. (await store.ListUsesAsync(side, partyCode?.Trim().ToUpperInvariant(), recordId, cancellationToken)).Select(u => u.ToDto())];

    public async Task<Result<OpenCreditDto>> UseAsync(TradeSide side, UseCreditRequest request, CancellationToken cancellationToken)
    {
        var validation = await useValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return validation.ToError();
        }

        return await unitOfWork.InTransactionAsync<OpenCreditDto>(async ct =>
        {
            var source = await store.LockSourceAsync(side, request.Kind, request.SourceId, ct);
            if (source is null)
            {
                return LedgerErrors.CreditNotFound(request.SourceId);
            }

            var party = await store.GetPartyAsync(side, source.PartyCode, ct);
            var currency = await currencies.GetAsync(source.CurrencyCode, false, ct);
            var baseCurrency = await currencies.GetBaseAsync(ct);
            if (party is null || currency is null || baseCurrency is null)
            {
                return LedgerErrors.BaseCurrencyMissing;
            }

            if (request.Allocations.Any(a => decimal.Round(a.Amount, currency.DecimalPlaces) != a.Amount)
                || request.Allocations.Select(a => a.DocumentId).Distinct().Count() != request.Allocations.Count)
            {
                return LedgerErrors.AllocationsInvalid;
            }

            if (request.Date < source.Date)
            {
                return LedgerErrors.DateBefore(source.Number, source.Date);
            }

            var documents = (await store.LockDocumentsAsync(side, [.. request.Allocations.Select(a => a.DocumentId)], ct)).ToDictionary(d => d.Id);
            foreach (var a in request.Allocations)
            {
                if (!documents.TryGetValue(a.DocumentId, out var document))
                {
                    return side == TradeSide.Receivable ? LedgerErrors.InvoiceNotFound(a.DocumentId) : LedgerErrors.BillNotFound(a.DocumentId);
                }

                if (document.PartyId != source.PartyId)
                {
                    return LedgerErrors.DocumentOfAnotherParty(document.Number);
                }

                if (request.Date < document.Date)
                {
                    return LedgerErrors.DateBefore(document.Number, document.Date);
                }

                var settled = source.UseCredit(a.Amount) is { IsFailure: true } tooMuch ? tooMuch : document.ApplyPayment(a.Amount);
                if (settled.IsFailure)
                {
                    return settled.Error;
                }

                var journal = await PostDifferenceAsync(side, party, source, document, request.Date, a.Amount, baseCurrency, ct);
                if (journal.IsFailure)
                {
                    return journal.Error;
                }

                store.Add(CreditUse.ForDocument(side, source, document, request.Date, a.Amount, journal.Value.JournalId));
            }

            await unitOfWork.SaveChangesAsync(ct);
            return source.ToOpenCredit();
        }, cancellationToken);
    }

    public async Task<IReadOnlyList<RefundDto>> ListRefundsAsync(TradeSide side, string? partyCode, CancellationToken cancellationToken) =>
        [.. (await store.ListRefundsAsync(side, partyCode?.Trim().ToUpperInvariant(), cancellationToken)).Select(r => r.ToDto())];

    public async Task<Result<RefundDto>> GetRefundAsync(TradeSide side, Guid id, CancellationToken cancellationToken) =>
        await store.GetRefundAsync(side, id, false, cancellationToken) is { } r ? r.ToDto() : LedgerErrors.RefundNotFound(id);

    public async Task<Result<RefundDto>> SaveRefundAsync(TradeSide side, Guid? correctId, SaveRefundRequest request, CancellationToken cancellationToken)
    {
        var validation = await refundValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return validation.ToError();
        }

        var source = await store.GetSourceAsync(side, request.Kind, request.SourceId, cancellationToken);
        if (source is null)
        {
            return LedgerErrors.CreditNotFound(request.SourceId);
        }

        var currency = await currencies.GetAsync(source.CurrencyCode, false, cancellationToken);
        if (currency is null)
        {
            return LedgerErrors.CurrencyNotFound(source.CurrencyCode);
        }

        var bank = (await accounts.GetByCodesAsync([request.BankAccountCode.Trim()], cancellationToken)).FirstOrDefault();
        if (bank is null)
        {
            return LedgerErrors.AccountNotFound(request.BankAccountCode);
        }

        if (bank.Type != AccountType.Asset)
        {
            return LedgerErrors.AccountWrongType(bank.Code, nameof(AccountType.Asset));
        }

        return await unitOfWork.InTransactionAsync<RefundDto>(async ct =>
        {
            TradeRefund? existing = null;
            if (correctId is { } id)
            {
                await unitOfWork.LockAsync<TradeRefund>(id, ct);
                existing = await store.GetRefundAsync(side, id, true, ct);
                if (existing is null)
                {
                    return LedgerErrors.RefundNotFound(id);
                }
            }

            var receivable = side == TradeSide.Receivable;
            var number = existing?.Number
                ?? (receivable ? $"RFC-{await numbers.NextAsync("ar_refund", ct):D6}" : $"RFS-{await numbers.NextAsync("ap_refund", ct):D6}");
            var created = TradeRefund.Create(side, number, source, request.Date, request.Amount, currency.DecimalPlaces, bank.Code, request.Reference);
            if (created.IsFailure)
            {
                return created.Error;
            }

            var refund = existing ?? created.Value;
            if (existing is null)
            {
                store.Add(refund);
            }
            else
            {
                var corrected = existing.Correct(created.Value);
                if (corrected.IsFailure)
                {
                    return corrected.Error;
                }

                await unitOfWork.SaveChangesAsync(ct); // before it can be approved by policy: content changes only while it waits
            }

            refund.ApplyApprovalPolicy(approvals, receivable ? ArRefund.RecordType : ApRefund.RecordType, currentUser, clock.UtcNow);
            if (refund.Status == ApprovalStatus.Approved)
            {
                var posted = await PostRefundAsync(refund, ct);
                return posted.IsFailure ? posted.Error : refund.ToDto();
            }

            await unitOfWork.SaveChangesAsync(ct);
            return refund.ToDto();
        }, cancellationToken);
    }

    public Task<Result<RefundDto>> DecideRefundAsync(TradeSide side, Guid id, bool approve, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        unitOfWork.InTransactionAsync<RefundDto>(async ct =>
        {
            await unitOfWork.LockAsync<TradeRefund>(id, ct);
            var refund = await store.GetRefundAsync(side, id, true, ct);
            if (refund is null)
            {
                return LedgerErrors.RefundNotFound(id);
            }

            var decided = approve
                ? refund.Approve(currentUser, request?.Remarks, clock.UtcNow, request?.ChangedAt)
                : refund.Reject(currentUser, request?.Remarks, clock.UtcNow, request?.ChangedAt);
            if (decided.IsFailure)
            {
                return decided.Error;
            }

            if (approve)
            {
                var posted = await PostRefundAsync(refund, ct);
                return posted.IsFailure ? posted.Error : refund.ToDto();
            }

            await unitOfWork.SaveChangesAsync(ct);
            return refund.ToDto();
        }, cancellationToken);

    /// <summary>
    /// The credit and the invoice are on the party's account at their own rates; settling one with the other leaves the difference there,
    /// which is a realised gain or loss. Nothing to post when the rates are the same.
    /// </summary>
    private async Task<Result<Difference>> PostDifferenceAsync(
        TradeSide side, TradeParty party, ICreditSource source, IOpenDocument document, DateOnly date, decimal amount, Currency baseCurrency, CancellationToken ct)
    {
        var left = baseCurrency.Round(amount * (source.ExchangeRate ?? 1m)) - baseCurrency.Round(amount * (document.ExchangeRate ?? 1m));
        if (left == 0)
        {
            return new Difference(null);
        }

        if (options.CurrentValue.RealizedFxAccountCode is not { Length: > 0 } fx)
        {
            return LedgerErrors.FxAccountMissing;
        }

        var sign = side == TradeSide.Receivable ? 1 : -1;
        var text = $"{source.PartyCode} {source.Number} {document.Number}";
        var journal = await posting.PostAsync(
            new PostJournalCommand(date, source.Number, $"Exchange difference {text}",
                [TradePosting.Line(party.ControlAccountCode, sign * left, text), TradePosting.Line(fx, -sign * left, text)], "fin"), ct);
        return journal.IsFailure ? journal.Error : new Difference(journal.Value.JournalId);
    }

    private sealed record Difference(Guid? JournalId);

    /// <summary>Dr receivable, Cr bank (or Dr bank, Cr payable): the credit at the rate it came in at, the money at today's, the rest realised FX.</summary>
    private async Task<Result> PostRefundAsync(TradeRefund refund, CancellationToken ct)
    {
        var source = await store.LockSourceAsync(refund.Side, refund.SourceKind, refund.SourceId, ct);
        var party = await store.GetPartyAsync(refund.Side, refund.PartyCode, ct);
        var baseCurrency = await currencies.GetBaseAsync(ct);
        if (source is null || party is null || baseCurrency is null)
        {
            return source is null ? LedgerErrors.CreditNotFound(refund.SourceId) : LedgerErrors.BaseCurrencyMissing;
        }

        var used = source.UseCredit(refund.Amount); // may have gone to an invoice since the refund was entered
        if (used.IsFailure)
        {
            return used;
        }

        var conversion = await exchange.ConvertToBaseAsync(refund.CurrencyCode, refund.Amount, refund.Date, ct);
        if (conversion.IsFailure)
        {
            return conversion.Error;
        }

        var sign = refund.Side == TradeSide.Receivable ? 1 : -1;
        var credit = baseCurrency.Round(refund.Amount * (source.ExchangeRate ?? 1m));
        var cash = baseCurrency.Round(refund.Amount * conversion.Value.Rate);
        var text = $"{refund.PartyCode} {refund.Number}";
        var lines = new List<PostingLine> { TradePosting.Line(party.ControlAccountCode, sign * credit, text), TradePosting.Line(refund.BankAccountCode, -sign * cash, text) };
        if (credit != cash)
        {
            if (options.CurrentValue.RealizedFxAccountCode is not { Length: > 0 } fx)
            {
                return LedgerErrors.FxAccountMissing;
            }

            lines.Add(TradePosting.Line(fx, -sign * (credit - cash), "Realised FX"));
        }

        var journal = await posting.PostAsync(
            new PostJournalCommand(refund.Date, refund.Number, $"{(sign > 0 ? "AR" : "AP")} refund {refund.Number} {refund.PartyCode}", lines, "fin"), ct);
        if (journal.IsFailure)
        {
            return journal.Error;
        }

        var marked = refund.MarkPosted(journal.Value.JournalId, conversion.Value.Rate, conversion.Value.RateDate);
        if (marked.IsFailure)
        {
            return marked;
        }

        store.Add(CreditUse.ForRefund(source, refund, journal.Value.JournalId));
        await unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}
