using FluentValidation;
using Zen36.Modules.Ledger.Application.Dtos;
using Zen36.Modules.Ledger.Application.Interfaces;
using Zen36.Modules.Ledger.Application.Validators;
using Zen36.Modules.Ledger.Contracts;
using Zen36.Modules.Ledger.Domain;
using Zen36.SharedKernel;

namespace Zen36.Modules.Ledger.Application.Services;

/// <summary>
/// The posting engine. Serves the Ledger's own API (<see cref="IJournalService"/>) and every other module
/// (<see cref="IPostingService"/>). All journals go through <see cref="PostResolvedAsync"/>.
/// </summary>
public sealed class JournalService(
    IAccountRepository accounts,
    IJournalRepository journals,
    IFiscalPeriodRepository periods,
    IPostingRuleRepository rules,
    ILedgerUnitOfWork unitOfWork,
    IValidator<PostJournalRequest> postValidator,
    IValidator<ReverseJournalRequest> reverseValidator,
    IValidator<PostByRuleRequest> byRuleValidator) : IJournalService, IPostingService
{
    private const string LedgerModuleCode = "fin";

    public async Task<Result<JournalEntryDto>> PostAsync(PostJournalRequest request, CancellationToken cancellationToken)
    {
        var validation = await postValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return validation.ToError();
        }

        var ids = request.Lines.Select(l => l.AccountId).Distinct().ToList();
        var found = (await accounts.GetByIdsAsync(ids, cancellationToken)).ToDictionary(a => a.Id);

        var specs = new List<JournalLineSpec>();
        foreach (var line in request.Lines)
        {
            if (!found.TryGetValue(line.AccountId, out var account))
            {
                return LedgerErrors.AccountNotFound(line.AccountId.ToString());
            }

            if (!account.IsActive)
            {
                return LedgerErrors.AccountInactive(account.Code);
            }

            specs.Add(new JournalLineSpec(account.Id, account.Code, line.Debit, line.Credit, line.Memo));
        }

        var posted = await PostResolvedAsync(request.EntryDate, request.Reference, request.Description, specs, LedgerModuleCode, cancellationToken);
        return posted.IsSuccess ? posted.Value.ToDto() : posted.Error;
    }

    async Task<Result<PostedJournal>> IPostingService.PostAsync(PostJournalCommand command, CancellationToken cancellationToken)
    {
        var specs = await ResolveByCodesAsync(command.Lines, cancellationToken);
        if (specs.IsFailure)
        {
            return specs.Error;
        }

        var key = string.IsNullOrWhiteSpace(command.IdempotencyKey) ? null : command.IdempotencyKey.Trim();
        if (key is { Length: > 100 })
        {
            return LedgerErrors.IdempotencyKeyTooLong;
        }

        if (key is not null && await journals.FindByIdempotencyKeyAsync(key, cancellationToken) is { } earlier)
        {
            return new PostedJournal(earlier.Id, earlier.Number);
        }

        var posted = await PostResolvedAsync(command.EntryDate, command.Reference, command.Description, specs.Value, command.SourceModule, cancellationToken, key);
        if (posted.IsFailure && posted.Error == LedgerErrors.IdempotencyKeyUsed && await journals.FindByIdempotencyKeyAsync(key!, cancellationToken) is { } raced)
        {
            return new PostedJournal(raced.Id, raced.Number);
        }

        return posted.IsSuccess ? new PostedJournal(posted.Value.Id, posted.Value.Number) : posted.Error;
    }

    public async Task<Result<JournalEntryDto>> PostByRuleAsync(PostByRuleRequest request, CancellationToken cancellationToken)
    {
        var validation = await byRuleValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return validation.ToError();
        }

        var posted = await PostByRuleCoreAsync(
            request.RuleCode, request.EntryDate, request.Reference, request.Description, request.Amounts, LedgerModuleCode, cancellationToken);
        return posted.IsSuccess ? posted.Value.ToDto() : posted.Error;
    }

    async Task<Result<PostedJournal>> IPostingService.PostByRuleAsync(PostByRuleCommand command, CancellationToken cancellationToken)
    {
        var posted = await PostByRuleCoreAsync(
            command.RuleCode, command.EntryDate, command.Reference, command.Description, command.Amounts, command.SourceModule, cancellationToken);
        return posted.IsSuccess ? new PostedJournal(posted.Value.Id, posted.Value.Number) : posted.Error;
    }

    public Task<IReadOnlyList<JournalSummaryDto>> ListAsync(JournalFilter filter, CancellationToken cancellationToken) =>
        journals.ListAsync(filter with { Take = Math.Clamp(filter.Take, 1, 200) }, cancellationToken);

    public async Task<Result<JournalEntryDto>> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var entry = await journals.GetAsync(id, cancellationToken);
        return entry is null ? LedgerErrors.JournalNotFound : entry.ToDto();
    }

    public async Task<Result<JournalEntryDto>> ReverseAsync(Guid id, ReverseJournalRequest request, CancellationToken cancellationToken)
    {
        var validation = await reverseValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return validation.ToError();
        }

        var reversal = await unitOfWork.InTransactionAsync<JournalEntry>(
            async ct =>
            {
                var original = await journals.GetAsync(id, ct);
                if (original is null)
                {
                    return LedgerErrors.JournalNotFound;
                }

                var open = await EnsurePeriodOpenAsync(request.EntryDate, ct);
                if (open.IsFailure)
                {
                    return open.Error;
                }

                var number = await journals.NextNumberAsync(ct);
                var result = original.Reverse(number, request.EntryDate, request.Description);
                if (result.IsFailure)
                {
                    return result.Error;
                }

                journals.Add(result.Value);
                await unitOfWork.SaveChangesAsync(ct);
                return result.Value;
            },
            cancellationToken);

        return reversal.IsSuccess ? reversal.Value.ToDto() : reversal.Error;
    }

    private async Task<Result<JournalEntry>> PostByRuleCoreAsync(
        string ruleCode,
        DateOnly entryDate,
        string? reference,
        string description,
        IReadOnlyDictionary<string, decimal> amounts,
        string sourceModule,
        CancellationToken cancellationToken)
    {
        var rule = await rules.GetAsync(ruleCode.Trim().ToLowerInvariant(), track: false, cancellationToken);
        if (rule is null)
        {
            return LedgerErrors.RuleNotFound(ruleCode);
        }

        var applied = rule.Apply(amounts);
        if (applied.IsFailure)
        {
            return applied.Error;
        }

        var lines = applied.Value.Select(l => new PostingLine(l.AccountCode, l.Debit, l.Credit, l.Memo)).ToList();
        var specs = await ResolveByCodesAsync(lines, cancellationToken);
        if (specs.IsFailure)
        {
            return specs.Error;
        }

        // Balance, line count and the closed-period check are the same as for any other journal.
        return await PostResolvedAsync(entryDate, reference, description, specs.Value, sourceModule, cancellationToken);
    }

    private async Task<Result<IReadOnlyList<JournalLineSpec>>> ResolveByCodesAsync(IReadOnlyList<PostingLine> lines, CancellationToken cancellationToken)
    {
        var codes = lines.Select(l => l.AccountCode).Distinct().ToList();
        var found = (await accounts.GetByCodesAsync(codes, cancellationToken)).ToDictionary(a => a.Code);

        var specs = new List<JournalLineSpec>();
        foreach (var line in lines)
        {
            if (!found.TryGetValue(line.AccountCode, out var account))
            {
                return LedgerErrors.AccountNotFound(line.AccountCode);
            }

            if (!account.IsActive)
            {
                return LedgerErrors.AccountInactive(account.Code);
            }

            specs.Add(new JournalLineSpec(account.Id, account.Code, line.Debit, line.Credit, line.Memo));
        }

        return specs;
    }

    /// <summary>Checked before a number is taken, so a refused journal never burns a number.</summary>
    private async Task<Result> EnsurePeriodOpenAsync(DateOnly date, CancellationToken ct) =>
        FiscalPeriod.EnsureCanPost(await periods.GetForPostingAsync(date, ct), date);

    private Task<Result<JournalEntry>> PostResolvedAsync(
        DateOnly entryDate,
        string? reference,
        string description,
        IReadOnlyList<JournalLineSpec> specs,
        string sourceModule,
        CancellationToken cancellationToken,
        string? idempotencyKey = null) =>
        unitOfWork.InTransactionAsync<JournalEntry>(
            async ct =>
            {
                var open = await EnsurePeriodOpenAsync(entryDate, ct);
                if (open.IsFailure)
                {
                    return open.Error;
                }

                var number = await journals.NextNumberAsync(ct);

                // The number counter is row-locked, so a racing post with the same key has committed by now:
                // fail (rolling the number back, no gap) and let the caller return the earlier journal.
                if (idempotencyKey is not null && await journals.FindByIdempotencyKeyAsync(idempotencyKey, ct) is not null)
                {
                    return LedgerErrors.IdempotencyKeyUsed;
                }

                var result = JournalEntry.Post(number, entryDate, reference, description, specs, sourceModule, idempotencyKey);
                if (result.IsFailure)
                {
                    return result.Error;
                }

                journals.Add(result.Value);
                await unitOfWork.SaveChangesAsync(ct);
                return result.Value;
            },
            cancellationToken);
}
