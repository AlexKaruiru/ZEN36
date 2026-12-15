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
    ILedgerUnitOfWork unitOfWork,
    IValidator<PostJournalRequest> postValidator,
    IValidator<ReverseJournalRequest> reverseValidator) : IJournalService, IPostingService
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
        var codes = command.Lines.Select(l => l.AccountCode).Distinct().ToList();
        var found = (await accounts.GetByCodesAsync(codes, cancellationToken)).ToDictionary(a => a.Code);

        var specs = new List<JournalLineSpec>();
        foreach (var line in command.Lines)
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

        var posted = await PostResolvedAsync(command.EntryDate, command.Reference, command.Description, specs, command.SourceModule, cancellationToken);
        return posted.IsSuccess ? new PostedJournal(posted.Value.Id, posted.Value.Number) : posted.Error;
    }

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

    private Task<Result<JournalEntry>> PostResolvedAsync(
        DateOnly entryDate,
        string? reference,
        string description,
        IReadOnlyList<JournalLineSpec> specs,
        string sourceModule,
        CancellationToken cancellationToken) =>
        unitOfWork.InTransactionAsync<JournalEntry>(
            async ct =>
            {
                var number = await journals.NextNumberAsync(ct);
                var result = JournalEntry.Post(number, entryDate, reference, description, specs, sourceModule);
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
