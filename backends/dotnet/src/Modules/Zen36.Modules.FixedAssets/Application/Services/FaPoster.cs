using Zen36.Modules.FixedAssets.Application.Interfaces;
using Zen36.Modules.FixedAssets.Domain;
using Zen36.Modules.Ledger.Contracts;
using Zen36.SharedKernel;

namespace Zen36.Modules.FixedAssets.Application.Services;

/// <summary>
/// Sends an approved document to the ledger and applies its effects. Call inside an FA transaction with the document
/// (and any asset it changes) row-locked. The ledger commits on its own; the idempotency key makes a retry after a
/// lost FA save return the same journal, so effects are applied exactly once. A ledger refusal is stored on the
/// document (PostingError) and committed, so the caller can report it and the user can post again.
/// </summary>
public sealed class FaPoster(IPostingService posting, IFaUnitOfWork unitOfWork)
{
    public const string SourceModule = "fa";

    public async Task<Result> PostAsync(
        FaDocument document,
        string recordType,
        DateOnly date,
        string description,
        IReadOnlyList<(string Account, decimal Debit, decimal Credit)> lines,
        Func<Result> applyEffects,
        CancellationToken cancellationToken)
    {
        if (!document.ReadyToPost)
        {
            return FaErrors.NotPostable(document.Number);
        }

        var command = new PostJournalCommand(
            date, document.Number, description, lines.Select(l => new PostingLine(l.Account, l.Debit, l.Credit)).ToList(),
            SourceModule, $"fa:{recordType}:{document.Id:N}");
        var journal = await posting.PostAsync(command, cancellationToken);
        if (journal.IsFailure)
        {
            document.MarkPostingFailed(journal.Error.Message);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return Result.Success();
        }

        var marked = document.MarkPosted(journal.Value.JournalId);
        if (marked.IsFailure)
        {
            return marked;
        }

        var applied = applyEffects();
        if (applied.IsFailure)
        {
            return applied;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

internal static class AccountChecks
{
    /// <summary>Each code must exist in the chart of accounts, be active and be one of the allowed types.</summary>
    public static async Task<Result> CheckAsync(this IChartOfAccounts chart, IReadOnlyList<(string Code, string[] Types)> wanted, CancellationToken cancellationToken)
    {
        var found = (await chart.GetAsync(wanted.Select(w => w.Code.Trim()).Distinct().ToList(), cancellationToken)).ToDictionary(a => a.Code);
        foreach (var (code, types) in wanted)
        {
            if (!found.TryGetValue(code.Trim(), out var account))
            {
                return FaErrors.AccountNotFound(code);
            }

            if (!account.IsActive)
            {
                return FaErrors.AccountInactive(code);
            }

            if (!types.Contains(account.Type))
            {
                return FaErrors.AccountWrongType(code, string.Join(" or ", types));
            }
        }

        return Result.Success();
    }

    public static readonly string[] Asset = ["Asset"];

    public static readonly string[] Expense = ["Expense"];

    /// <summary>Revaluation reserve.</summary>
    public static readonly string[] Equity = ["Equity"];

    public static readonly string[] IncomeOrExpense = ["Income", "Expense"];

    /// <summary>Where an asset's cost comes from: bank, payables, or an equity/clearing account for take-on.</summary>
    public static readonly string[] Funding = ["Asset", "Liability", "Equity"];
}
