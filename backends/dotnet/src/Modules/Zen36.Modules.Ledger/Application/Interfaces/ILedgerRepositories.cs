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

    /// <summary>Runs the work in one database transaction; commits only if the result is a success.</summary>
    Task<SharedKernel.Result<T>> InTransactionAsync<T>(Func<CancellationToken, Task<SharedKernel.Result<T>>> work, CancellationToken cancellationToken);
}
