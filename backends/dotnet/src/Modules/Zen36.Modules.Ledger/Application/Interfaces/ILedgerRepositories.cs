using Zen36.Modules.Ledger.Domain;

namespace Zen36.Modules.Ledger.Application.Interfaces;

// Ports. Adapters live in Infrastructure/Repositories (EF Core now; a stored-procedure adapter can be added
// for customers who want procs, and must pass the same tests).
public interface IAccountRepository
{
    Task<IReadOnlyList<Account>> ListAsync(CancellationToken cancellationToken);

    Task<bool> CodeExistsAsync(string code, CancellationToken cancellationToken);

    Task<IReadOnlyList<Account>> GetByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);

    Task<IReadOnlyList<Account>> GetByCodesAsync(IReadOnlyCollection<string> codes, CancellationToken cancellationToken);

    void Add(Account account);
}

public interface IPostingRuleRepository
{
    Task<IReadOnlyList<PostingRule>> ListAsync(CancellationToken cancellationToken);

    /// <summary>With lines. <paramref name="track"/> true for changes.</summary>
    Task<PostingRule?> GetAsync(string code, bool track, CancellationToken cancellationToken);

    /// <summary>Includes soft-deleted rules: codes are never reused.</summary>
    Task<bool> CodeExistsAsync(string code, CancellationToken cancellationToken);

    void Add(PostingRule rule);
}

public interface IFiscalPeriodRepository
{
    Task<IReadOnlyList<FiscalPeriod>> ListAsync(CancellationToken cancellationToken);

    /// <summary>Tracked and row-locked (FOR UPDATE), for close/reopen: two racing calls run one after the
    /// other, so the second sees the first's result. Call inside InTransactionAsync.</summary>
    Task<FiscalPeriod?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken);

    Task<bool> CodeExistsAsync(string code, CancellationToken cancellationToken);

    /// <summary>The first period whose dates overlap [start, end], if any.</summary>
    Task<FiscalPeriod?> FindOverlappingAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken);

    /// <summary>
    /// The period covering <paramref name="date"/>, share-locked until the transaction ends, so the period
    /// can't be closed while a journal is being posted into it. Call inside InTransactionAsync.
    /// </summary>
    Task<FiscalPeriod?> GetForPostingAsync(DateOnly date, CancellationToken cancellationToken);

    void Add(FiscalPeriod period);
}

public interface IJournalRepository
{
    Task<JournalEntry?> GetAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Next gap-free journal number. Must be called inside <see cref="ILedgerUnitOfWork.InTransactionAsync{T}"/>.</summary>
    Task<long> NextNumberAsync(CancellationToken cancellationToken);

    void Add(JournalEntry entry);
}

public interface ILedgerUnitOfWork
{
    Task SaveChangesAsync(CancellationToken cancellationToken);

    /// <summary>Saves; returns false (instead of throwing) when a unique or exclusion constraint refused it,
    /// i.e. someone else saved a clashing row at the same moment.</summary>
    Task<bool> TrySaveChangesAsync(CancellationToken cancellationToken);

    /// <summary>Runs the work in one database transaction; commits only if the result is a success.</summary>
    Task<SharedKernel.Result<T>> InTransactionAsync<T>(Func<CancellationToken, Task<SharedKernel.Result<T>>> work, CancellationToken cancellationToken);
}
