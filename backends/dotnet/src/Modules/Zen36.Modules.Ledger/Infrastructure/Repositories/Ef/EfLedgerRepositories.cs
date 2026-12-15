using Microsoft.EntityFrameworkCore;
using Zen36.Modules.Ledger.Application.Interfaces;
using Zen36.Modules.Ledger.Domain;
using Zen36.SharedKernel;

namespace Zen36.Modules.Ledger.Infrastructure.Repositories.Ef;

internal sealed class EfAccountRepository(LedgerDbContext db) : IAccountRepository
{
    public async Task<IReadOnlyList<Account>> ListAsync(CancellationToken cancellationToken) =>
        await db.Accounts.AsNoTracking().OrderBy(a => a.Code).ToListAsync(cancellationToken);

    public Task<bool> CodeExistsAsync(string code, CancellationToken cancellationToken) =>
        db.Accounts.AnyAsync(a => a.Code == code, cancellationToken);

    public async Task<IReadOnlyList<Account>> GetByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) =>
        await db.Accounts.AsNoTracking().Where(a => ids.Contains(a.Id)).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Account>> GetByCodesAsync(IReadOnlyCollection<string> codes, CancellationToken cancellationToken) =>
        await db.Accounts.AsNoTracking().Where(a => codes.Contains(a.Code)).ToListAsync(cancellationToken);

    public void Add(Account account) => db.Accounts.Add(account);
}

internal sealed class EfJournalRepository(LedgerDbContext db) : IJournalRepository
{
    public Task<JournalEntry?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        db.JournalEntries.Include(e => e.Lines).FirstOrDefaultAsync(e => e.Id == id, cancellationToken);

    public async Task<long> NextNumberAsync(CancellationToken cancellationToken)
    {
        // Row lock held until the surrounding transaction ends, so numbers are gap-free and never repeat.
        var numbers = await db.Database
            .SqlQuery<long>($"UPDATE ledger.journal_counters SET last_number = last_number + 1 WHERE id = 1 RETURNING last_number AS \"Value\"")
            .ToListAsync(cancellationToken);
        return numbers.Single();
    }

    public void Add(JournalEntry entry) => db.JournalEntries.Add(entry);
}

internal sealed class EfLedgerUnitOfWork(LedgerDbContext db) : ILedgerUnitOfWork
{
    public Task SaveChangesAsync(CancellationToken cancellationToken) => db.SaveChangesAsync(cancellationToken);

    public async Task<Result<T>> InTransactionAsync<T>(Func<CancellationToken, Task<Result<T>>> work, CancellationToken cancellationToken)
    {
        if (db.Database.CurrentTransaction is not null)
        {
            return await work(cancellationToken);
        }

        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var result = await work(cancellationToken);
        if (result.IsSuccess)
        {
            await tx.CommitAsync(cancellationToken);
        }
        else
        {
            await tx.RollbackAsync(cancellationToken);
        }

        return result;
    }
}
