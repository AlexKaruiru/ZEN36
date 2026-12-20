using Microsoft.EntityFrameworkCore;
using Npgsql;
using Zen36.Modules.Legal.Application.Interfaces;
using Zen36.Modules.Legal.Domain;
using Zen36.SharedKernel;

namespace Zen36.Modules.Legal.Infrastructure.Repositories.Ef;

internal sealed class EfLegalRepository(LegalDbContext db) : ILegalRepository
{
    public async Task<IReadOnlyList<LegalContract>> ListContractsAsync(CancellationToken cancellationToken) =>
        await db.Contracts.AsNoTracking().Include(c => c.Renewals).OrderByDescending(c => c.Number).Take(1000).ToListAsync(cancellationToken);

    public Task<LegalContract?> GetContractAsync(Guid id, bool track, CancellationToken cancellationToken)
    {
        var query = db.Contracts.Include(c => c.Renewals).Where(c => c.Id == id);
        return (track ? query : query.AsNoTracking()).FirstOrDefaultAsync(cancellationToken);
    }

    public void Add(LegalContract contract) => db.Contracts.Add(contract);

    public async Task<IReadOnlyList<LegalCase>> ListCasesAsync(bool openOnly, CancellationToken cancellationToken) =>
        await db.Cases.AsNoTracking().Include(c => c.Events).Where(c => !openOnly || c.ClosedOn == null).OrderByDescending(c => c.Number).Take(1000).ToListAsync(cancellationToken);

    public Task<LegalCase?> GetCaseAsync(Guid id, bool track, CancellationToken cancellationToken)
    {
        var query = db.Cases.Include(c => c.Events).Where(c => c.Id == id);
        return (track ? query : query.AsNoTracking()).FirstOrDefaultAsync(cancellationToken);
    }

    public void Add(LegalCase legalCase) => db.Cases.Add(legalCase);

    public async Task<IReadOnlyList<Obligation>> ListObligationsAsync(CancellationToken cancellationToken) =>
        await db.Obligations.AsNoTracking().Include(o => o.Completions).OrderBy(o => o.NextDueDate).ThenBy(o => o.Number).Take(1000).ToListAsync(cancellationToken);

    public Task<Obligation?> GetObligationAsync(Guid id, bool track, CancellationToken cancellationToken)
    {
        var query = db.Obligations.Include(o => o.Completions).Where(o => o.Id == id);
        return (track ? query : query.AsNoTracking()).FirstOrDefaultAsync(cancellationToken);
    }

    public void Add(Obligation obligation) => db.Obligations.Add(obligation);

    public async Task<IReadOnlyList<LegalFee>> ListFeesAsync(Guid? caseId, Guid? contractId, CancellationToken cancellationToken) =>
        await db.Fees.AsNoTracking().Where(f => (caseId == null || f.CaseId == caseId) && (contractId == null || f.ContractId == contractId))
            .OrderByDescending(f => f.Number).ToListAsync(cancellationToken);

    public void Add(LegalFee fee) => db.Fees.Add(fee);
}

internal sealed class EfLegalUnitOfWork(LegalDbContext db) : ILegalUnitOfWork
{
    public Task SaveChangesAsync(CancellationToken cancellationToken) => db.SaveChangesAsync(cancellationToken);

    public async Task<bool> TrySaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            db.ChangeTracker.Clear();
            return false;
        }
    }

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

    public async Task<long> NextNumberAsync(string series, CancellationToken cancellationToken)
    {
        // Row lock held until the surrounding transaction ends: gap-free, never repeated.
        var numbers = await db.Database.SqlQuery<long>($"""
            INSERT INTO legal.document_counters (series, last_number) VALUES ({series}, 1)
            ON CONFLICT (series) DO UPDATE SET last_number = legal.document_counters.last_number + 1
            RETURNING last_number AS "Value"
            """).ToListAsync(cancellationToken);
        return numbers.Single();
    }

    public async Task LockAsync<TEntity>(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
        where TEntity : class
    {
        if (ids.Count == 0)
        {
            return;
        }

        // Table name comes from the EF model (never from input); ids are a parameter.
        var table = db.Model.FindEntityType(typeof(TEntity))!.GetTableName();
        var sql = "SELECT 1 FROM " + LegalDbContext.SchemaName + "." + table + " WHERE id = ANY(@ids) ORDER BY id FOR UPDATE";
        await db.Database.ExecuteSqlRawAsync(sql, [new NpgsqlParameter("ids", ids.ToArray())], cancellationToken);
    }
}
