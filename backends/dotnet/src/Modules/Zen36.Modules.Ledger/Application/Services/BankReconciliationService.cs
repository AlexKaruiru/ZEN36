using FluentValidation;
using Zen36.Modules.Ledger.Application.Dtos;
using Zen36.Modules.Ledger.Application.Interfaces;
using Zen36.Modules.Ledger.Application.Validators;
using Zen36.Modules.Ledger.Domain;
using Zen36.SharedKernel;

namespace Zen36.Modules.Ledger.Application.Services;

// Not yet: CSV/MT940/CAMT file import (lines come as JSON for now), duplicate-import detection, one statement line
// matched to several journal lines (or the other way round). See STATE.md.
public sealed class BankReconciliationService(
    IBankAccountRepository banks,
    IBankStatementRepository statements,
    IBookLineQueries books,
    ICurrencyRepository currencies,
    ILedgerUnitOfWork unitOfWork,
    IClock clock,
    IValidator<ImportStatementRequest> importValidator) : IBankReconciliationService
{
    public async Task<Result<IReadOnlyList<StatementLineDto>>> ListStatementAsync(string bankAccountCode, bool unmatchedOnly, CancellationToken cancellationToken)
    {
        var bank = await banks.GetAsync(Normalize(bankAccountCode), false, cancellationToken);
        if (bank is null)
        {
            return LedgerErrors.BankNotFound(bankAccountCode);
        }

        return (await statements.ListAsync(bank.Id, null, unmatchedOnly, false, cancellationToken)).Select(l => l.ToDto()).ToList();
    }

    public async Task<Result<IReadOnlyList<StatementLineDto>>> ImportStatementAsync(string bankAccountCode, ImportStatementRequest request, CancellationToken cancellationToken)
    {
        var validation = await importValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return validation.ToError();
        }

        var bank = await banks.GetAsync(Normalize(bankAccountCode), false, cancellationToken);
        if (bank is null)
        {
            return LedgerErrors.BankNotFound(bankAccountCode);
        }

        var currency = await currencies.GetAsync(bank.CurrencyCode, false, cancellationToken);
        if (currency is null)
        {
            return LedgerErrors.CurrencyNotFound(bank.CurrencyCode);
        }

        var lines = new List<BankStatementLine>();
        foreach (var l in request.Lines)
        {
            var created = BankStatementLine.Create(bank, l.LineDate, l.Description, l.Reference, l.Amount, currency.DecimalPlaces);
            if (created.IsFailure)
            {
                return created.Error;
            }

            lines.Add(created.Value);
        }

        statements.AddRange(lines);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return lines.Select(l => l.ToDto()).ToList();
    }

    public async Task<Result> DeleteStatementLineAsync(Guid id, CancellationToken cancellationToken)
    {
        var line = await statements.GetAsync(id, cancellationToken);
        if (line is null)
        {
            return LedgerErrors.StatementLineNotFound(id);
        }

        if (line.IsMatched)
        {
            return LedgerErrors.StatementLineAlreadyMatched;
        }

        statements.Remove(line);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    public async Task<Result<StatementLineDto>> MatchAsync(Guid statementLineId, MatchRequest request, CancellationToken cancellationToken)
    {
        var line = await statements.GetAsync(statementLineId, cancellationToken);
        if (line is null)
        {
            return LedgerErrors.StatementLineNotFound(statementLineId);
        }

        var bank = await banks.GetByIdAsync(line.BankAccountId, cancellationToken);
        var book = await books.GetAsync(request.JournalLineId, cancellationToken);
        if (bank is null || book is null || book.Value.AccountCode != bank.GlAccountCode)
        {
            return LedgerErrors.JournalLineNotOnBank(request.JournalLineId, bank?.GlAccountCode ?? "?");
        }

        if (await statements.JournalLineMatchedAsync(request.JournalLineId, cancellationToken))
        {
            return LedgerErrors.JournalLineAlreadyMatched;
        }

        var matched = line.Match(request.JournalLineId, book.Value.Line.Amount);
        if (matched.IsFailure)
        {
            return matched.Error;
        }

        // Two users matching the same journal line at once: the unique index refuses the second.
        return await unitOfWork.TrySaveChangesAsync(cancellationToken) ? line.ToDto() : LedgerErrors.JournalLineAlreadyMatched;
    }

    public async Task<Result<StatementLineDto>> UnmatchAsync(Guid statementLineId, CancellationToken cancellationToken)
    {
        var line = await statements.GetAsync(statementLineId, cancellationToken);
        if (line is null)
        {
            return LedgerErrors.StatementLineNotFound(statementLineId);
        }

        var unmatched = line.Unmatch();
        if (unmatched.IsFailure)
        {
            return unmatched.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return line.ToDto();
    }

    public async Task<Result<AutoMatchDto>> AutoMatchAsync(string bankAccountCode, CancellationToken cancellationToken)
    {
        var bank = await banks.GetAsync(Normalize(bankAccountCode), false, cancellationToken);
        if (bank is null)
        {
            return LedgerErrors.BankNotFound(bankAccountCode);
        }

        var open = await statements.ListAsync(bank.Id, null, unmatchedOnly: true, track: true, cancellationToken);
        var bookLines = await books.UnmatchedAsync(bank.GlAccountCode, null, cancellationToken);
        var pairs = BankMatcher.Suggest(open, bookLines);
        foreach (var (line, book) in pairs)
        {
            line.Match(book.JournalLineId, book.Amount);
        }

        if (pairs.Count == 0)
        {
            return new AutoMatchDto(0);
        }

        return await unitOfWork.TrySaveChangesAsync(cancellationToken) ? new AutoMatchDto(pairs.Count) : LedgerErrors.JournalLineAlreadyMatched;
    }

    public async Task<Result<ReconciliationDto>> ReconciliationAsync(string bankAccountCode, DateOnly? asOf, CancellationToken cancellationToken)
    {
        var bank = await banks.GetAsync(Normalize(bankAccountCode), false, cancellationToken);
        if (bank is null)
        {
            return LedgerErrors.BankNotFound(bankAccountCode);
        }

        var day = asOf ?? DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        var bookBalance = await books.BalanceAsync(bank.GlAccountCode, day, cancellationToken);
        var statementBalance = await statements.BalanceAsync(bank.Id, day, cancellationToken);
        var openBook = await books.UnmatchedAsync(bank.GlAccountCode, day, cancellationToken);
        var openStatement = await statements.ListAsync(bank.Id, day, unmatchedOnly: true, track: false, cancellationToken);
        var unmatchedBook = openBook.Sum(b => b.Amount);
        var unmatchedStatement = openStatement.Sum(s => s.Amount);
        var difference = bookBalance - (statementBalance + unmatchedBook - unmatchedStatement);

        return new ReconciliationDto(
            bank.Code, day, bookBalance, statementBalance, unmatchedBook, unmatchedStatement, difference,
            openBook.Select(b => b.ToDto()).ToList(), openStatement.Select(s => s.ToDto()).ToList());
    }

    private static string Normalize(string code) => code.Trim().ToUpperInvariant();
}
