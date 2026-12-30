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

/// <summary>Credit notes to customers and debit notes to suppliers. An invoice is cancelled with a note for all of it.</summary>
public sealed class TradeNoteService(
    ITradeCreditRepository store,
    ICurrencyRepository currencies,
    ITaxCodeRepository taxCodes,
    IAccountRepository accounts,
    IDocumentNumbers numbers,
    IExchangeRateService exchange,
    IPostingService posting,
    ILedgerUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IClock clock,
    IApprovalPolicy approvals,
    IOptionsMonitor<LedgerOptions> options,
    IValidator<SaveTradeNoteRequest> validator) : ITradeNoteService, ITradeNoteBooking
{
    public async Task<IReadOnlyList<TradeNoteDto>> ListAsync(TradeSide side, string? partyCode, Guid? documentId, CancellationToken cancellationToken) =>
        [.. (await store.ListNotesAsync(side, partyCode?.Trim().ToUpperInvariant(), documentId, cancellationToken)).Select(n => n.ToDto())];

    public async Task<Result<TradeNoteDto>> GetAsync(TradeSide side, Guid id, CancellationToken cancellationToken) =>
        await store.GetNoteAsync(side, id, false, cancellationToken) is { } n ? n.ToDto() : LedgerErrors.NoteNotFound(id);

    public Task<Result<TradeNoteDto>> SaveAsync(TradeSide side, Guid? correctId, SaveTradeNoteRequest request, CancellationToken cancellationToken) =>
        SaveCoreAsync(side, correctId, request, null, cancellationToken);

    public Task<Result<TradeNoteBooked>> CreditInvoiceAsync(CreditInvoiceCommand command, CancellationToken cancellationToken) =>
        BookAsync(
            TradeSide.Receivable, command.SourceModule, command.Reference,
            new SaveTradeNoteRequest(
                command.CustomerCode, command.Date, command.InvoiceId, null, command.Description,
                [.. command.Lines.Select(l => new TradeNoteLineRequest(l.Description, l.IncomeAccountCode, l.Quantity, l.UnitPrice, l.TaxCode))]),
            null, cancellationToken);

    public Task<Result<TradeNoteBooked>> DebitBillAsync(DebitBillCommand command, CancellationToken cancellationToken) =>
        BookAsync(
            TradeSide.Payable, command.SourceModule, command.Reference,
            new SaveTradeNoteRequest(
                command.SupplierCode, command.Date, command.BillId, null, command.Description,
                [.. command.Lines.Select(l => new TradeNoteLineRequest(l.Description, l.ExpenseAccountCode, l.Quantity, l.UnitPrice, l.TaxCode))]),
            [.. command.Lines.Select(l => l.BaseNet)], cancellationToken);

    /// <summary>The note this module booked under its reference before, or a new one.</summary>
    private async Task<Result<TradeNoteBooked>> BookAsync(
        TradeSide side, string module, string reference, SaveTradeNoteRequest request, IReadOnlyList<decimal?>? baseNets, CancellationToken cancellationToken)
    {
        if (await store.FindNoteAsync(module, reference, cancellationToken) is { } earlier)
        {
            return new TradeNoteBooked(earlier.Id, earlier.Number, earlier.GrossTotal, earlier.IsPosted);
        }

        var saved = await SaveCoreAsync(side, null, request, new NoteSource(module, reference, baseNets), cancellationToken);
        return saved.IsFailure ? saved.Error : new TradeNoteBooked(saved.Value.Id, saved.Value.Number, saved.Value.GrossTotal, saved.Value.JournalId is not null);
    }

    /// <param name="BaseNets">Per line, see <see cref="ApBillLineInput"/>.</param>
    private sealed record NoteSource(string Module, string Reference, IReadOnlyList<decimal?>? BaseNets);

    private async Task<Result<TradeNoteDto>> SaveCoreAsync(
        TradeSide side, Guid? correctId, SaveTradeNoteRequest request, NoteSource? source, CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return validation.ToError();
        }

        var checkedNote = await CheckAsync(side, request, source?.BaseNets, cancellationToken);
        if (checkedNote.IsFailure)
        {
            return checkedNote.Error;
        }

        return await unitOfWork.InTransactionAsync<TradeNoteDto>(async ct =>
        {
            TradeNote? existing = null;
            if (correctId is { } id)
            {
                await unitOfWork.LockAsync<TradeNote>(id, ct);
                existing = await store.GetNoteAsync(side, id, true, ct);
                if (existing is null)
                {
                    return LedgerErrors.NoteNotFound(id);
                }
            }

            var receivable = side == TradeSide.Receivable;
            var number = existing?.Number
                ?? (receivable ? $"CN-{await numbers.NextAsync("ar_credit_note", ct):D6}" : $"DBN-{await numbers.NextAsync("ap_debit_note", ct):D6}");
            var created = TradeNote.Create(side, number, checkedNote.Value);
            if (created.IsFailure)
            {
                return created.Error;
            }

            var note = existing ?? created.Value;
            if (existing is null)
            {
                if (source is { } from)
                {
                    note.SetSource(from.Module, from.Reference);
                }

                store.Add(note);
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

            note.ApplyApprovalPolicy(approvals, receivable ? ArCreditNote.RecordType : ApDebitNote.RecordType, currentUser, clock.UtcNow);
            if (note.Status == ApprovalStatus.Approved)
            {
                var posted = await PostAsync(note, ct);
                return posted.IsFailure ? posted.Error : note.ToDto();
            }

            await unitOfWork.SaveChangesAsync(ct);
            return note.ToDto();
        }, cancellationToken);
    }

    public Task<Result<TradeNoteDto>> DecideAsync(TradeSide side, Guid id, bool approve, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        unitOfWork.InTransactionAsync<TradeNoteDto>(async ct =>
        {
            await unitOfWork.LockAsync<TradeNote>(id, ct);
            var note = await store.GetNoteAsync(side, id, true, ct);
            if (note is null)
            {
                return LedgerErrors.NoteNotFound(id);
            }

            var decided = approve
                ? note.Approve(currentUser, request?.Remarks, clock.UtcNow, request?.ChangedAt)
                : note.Reject(currentUser, request?.Remarks, clock.UtcNow, request?.ChangedAt);
            if (decided.IsFailure)
            {
                return decided.Error;
            }

            if (approve)
            {
                var posted = await PostAsync(note, ct);
                return posted.IsFailure ? posted.Error : note.ToDto();
            }

            await unitOfWork.SaveChangesAsync(ct);
            return note.ToDto();
        }, cancellationToken);

    private async Task<Result<TradeNoteSpec>> CheckAsync(TradeSide side, SaveTradeNoteRequest request, IReadOnlyList<decimal?>? baseNets, CancellationToken ct)
    {
        var code = request.PartyCode.Trim().ToUpperInvariant();
        var party = await store.GetPartyAsync(side, code, ct);
        if (party is null)
        {
            return side == TradeSide.Receivable ? LedgerErrors.CustomerNotFound(code) : LedgerErrors.SupplierNotFound(code);
        }

        var currency = await currencies.GetAsync(party.CurrencyCode, false, ct);
        if (currency is null)
        {
            return LedgerErrors.CurrencyNotFound(party.CurrencyCode);
        }

        IOpenDocument? document = null;
        if (request.DocumentId is { } documentId)
        {
            document = await store.GetDocumentAsync(side, documentId, ct);
            if (document is null)
            {
                return side == TradeSide.Receivable ? LedgerErrors.InvoiceNotFound(documentId) : LedgerErrors.BillNotFound(documentId);
            }
        }

        var specs = new List<TradeNoteLineSpec>();
        foreach (var (i, l) in request.Lines.Index())
        {
            var net = currency.Round(l.Quantity * l.UnitPrice);
            var tax = 0m;
            var taxCode = string.IsNullOrWhiteSpace(l.TaxCode) ? null : l.TaxCode.Trim().ToUpperInvariant();
            if (taxCode is not null)
            {
                if (await taxCodes.GetAsync(taxCode, false, ct) is not { } found)
                {
                    return LedgerErrors.TaxCodeNotFound(taxCode);
                }

                // What is taken back may have a tax code that is no longer used for new invoices.
                var split = found.Calculate(net, inclusive: false, currency.DecimalPlaces, evenIfInactive: true);
                if (split.IsFailure)
                {
                    return split.Error;
                }

                tax = split.Value.Tax;
            }

            specs.Add(new TradeNoteLineSpec(l.Description, l.AccountCode, l.Quantity, l.UnitPrice, taxCode, net, tax, currency.IsBase ? null : baseNets?[i]));
        }

        var codes = specs.Select(x => x.AccountCode.Trim()).Distinct().ToList();
        var known = (await accounts.GetByCodesAsync(codes, ct)).Select(a => a.Code).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (codes.FirstOrDefault(c => !known.Contains(c)) is { } unknown)
        {
            return LedgerErrors.AccountNotFound(unknown);
        }

        return new TradeNoteSpec(party.Id, party.Code, party.CurrencyCode, request.Date, document, side == TradeSide.Payable ? request.PartyNumber : null, request.Description, specs);
    }

    /// <summary>
    /// The mirror image of an invoice (Dr income and output tax, Cr receivable) or of a bill (Dr payable, Cr expense and input tax), at the
    /// rate of the invoice or bill it is for, so that it clears exactly; without one, at the rate of the note's date. A line that takes back what
    /// was booked at another rate takes back exactly that; the difference is realised exchange gain or loss, as on the bill.
    /// </summary>
    private async Task<Result> PostAsync(TradeNote note, CancellationToken ct)
    {
        var party = await store.GetPartyAsync(note.Side, note.PartyCode, ct);
        var baseCurrency = await currencies.GetBaseAsync(ct);
        if (party is null || baseCurrency is null)
        {
            return party is null ? LedgerErrors.CustomerNotFound(note.PartyCode) : LedgerErrors.BaseCurrencyMissing;
        }

        IOpenDocument? document = null;
        var settles = 0m;
        decimal rate;
        DateOnly? rateDate = null;
        if (note.DocumentId is { } documentId)
        {
            document = (await store.LockDocumentsAsync(note.Side, [documentId], ct)).Single();
            var settled = note.SettleDocument(document);
            if (settled.IsFailure)
            {
                return settled.Error;
            }

            settles = settled.Value;
            rate = document.ExchangeRate ?? 1m;
        }
        else
        {
            var conversion = await exchange.ConvertToBaseAsync(note.CurrencyCode, note.GrossTotal, note.Date, ct);
            if (conversion.IsFailure)
            {
                return conversion.Error;
            }

            (rate, rateDate) = (conversion.Value.Rate, conversion.Value.RateDate);
        }

        var receivable = note.Side == TradeSide.Receivable;
        var takenBack = new Dictionary<string, decimal>();
        void TakeBack(string account, decimal amount) => takenBack[account] = takenBack.GetValueOrDefault(account) + amount;
        var fx = options.CurrentValue.RealizedFxAccountCode;
        foreach (var line in note.Lines)
        {
            var net = baseCurrency.Round(line.Net * rate);
            TakeBack(line.AccountCode, line.BaseNet ?? net);
            if (line.BaseNet is { } booked && booked != net)
            {
                if (string.IsNullOrWhiteSpace(fx))
                {
                    return LedgerErrors.FxAccountMissing;
                }

                TakeBack(fx, net - booked);
            }

            if (line.Tax != 0 && line.TaxCode is not null)
            {
                var tax = await taxCodes.GetAsync(line.TaxCode, false, ct);
                if ((receivable ? tax?.OutputAccountCode : tax?.InputAccountCode) is not { } taxAccount)
                {
                    return LedgerErrors.TaxCodeNotFound(line.TaxCode);
                }

                TakeBack(taxAccount, baseCurrency.Round(line.Tax * rate));
            }
        }

        var sign = receivable ? 1 : -1;
        var lines = takenBack.Where(t => t.Value != 0).Select(t => TradePosting.Line(t.Key, sign * t.Value)).ToList();
        lines.Add(TradePosting.Line(party.ControlAccountCode, -sign * takenBack.Values.Sum(), $"{note.PartyCode} {note.Number}"));
        var journal = await posting.PostAsync(
            new PostJournalCommand(note.Date, note.Number, $"{(receivable ? "AR credit" : "AP debit")} note {note.Number} {note.PartyCode}", lines, "fin"), ct);
        if (journal.IsFailure)
        {
            return journal.Error;
        }

        var marked = note.MarkPosted(journal.Value.JournalId, rate, rateDate);
        if (marked.IsFailure)
        {
            return marked;
        }

        if (document is not null && settles > 0)
        {
            var used = note.UseCredit(settles);
            if (used.IsFailure)
            {
                return used;
            }

            store.Add(CreditUse.ForDocument(note.Side, note, document, note.Date, settles, null));
        }

        await unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}

internal static class TradePosting
{
    /// <summary>Above 0 is a debit, below 0 a credit.</summary>
    public static PostingLine Line(string account, decimal amount, string? description = null) =>
        new(account, Math.Max(amount, 0), Math.Max(-amount, 0), description);
}
