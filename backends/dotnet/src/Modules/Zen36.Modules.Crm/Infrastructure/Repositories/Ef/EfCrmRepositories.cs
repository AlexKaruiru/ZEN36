using Microsoft.EntityFrameworkCore;
using Npgsql;
using Zen36.Modules.Crm.Application.Interfaces;
using Zen36.Modules.Crm.Domain;
using Zen36.SharedKernel;

namespace Zen36.Modules.Crm.Infrastructure.Repositories.Ef;

internal sealed class EfCrmRepository(CrmDbContext db) : ICrmRepository
{
    public async Task<IReadOnlyList<CrmAccount>> ListAccountsAsync(string? search, CancellationToken cancellationToken) =>
        await db.Accounts.AsNoTracking().Where(a => search == null || EF.Functions.ILike(a.Name, "%" + search + "%"))
            .OrderBy(a => a.Name).Take(1000).ToListAsync(cancellationToken);

    public Task<CrmAccount?> GetAccountAsync(Guid id, CancellationToken cancellationToken) => db.Accounts.FirstOrDefaultAsync(a => a.Id == id, cancellationToken);

    public Task<bool> AccountNameExistsAsync(string name, CancellationToken cancellationToken) =>
        db.Accounts.AnyAsync(a => a.Name.ToLower() == name.ToLower(), cancellationToken);

    public void Add(CrmAccount account) => db.Accounts.Add(account);

    public async Task<IReadOnlyList<Contact>> ListContactsAsync(Guid? accountId, CancellationToken cancellationToken) =>
        await db.Contacts.AsNoTracking().Where(c => accountId == null || c.AccountId == accountId).OrderBy(c => c.FullName).Take(1000).ToListAsync(cancellationToken);

    public Task<Contact?> GetContactAsync(Guid id, CancellationToken cancellationToken) => db.Contacts.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id, cancellationToken);

    public void Add(Contact contact) => db.Contacts.Add(contact);

    public async Task<IReadOnlyList<Lead>> ListLeadsAsync(bool openOnly, CancellationToken cancellationToken) =>
        await db.Leads.AsNoTracking().Where(l => !openOnly || l.Status == LeadStatus.New || l.Status == LeadStatus.Qualified)
            .OrderByDescending(l => l.Number).Take(1000).ToListAsync(cancellationToken);

    public Task<Lead?> GetLeadAsync(Guid id, bool track, CancellationToken cancellationToken)
    {
        var query = db.Leads.Where(l => l.Id == id);
        return (track ? query : query.AsNoTracking()).FirstOrDefaultAsync(cancellationToken);
    }

    public void Add(Lead lead) => db.Leads.Add(lead);

    public async Task<IReadOnlyList<Opportunity>> ListOpportunitiesAsync(Guid? accountId, bool openOnly, CancellationToken cancellationToken) =>
        await db.Opportunities.AsNoTracking().Include(o => o.History)
            .Where(o => (accountId == null || o.AccountId == accountId) && (!openOnly || (o.Stage != OpportunityStage.Won && o.Stage != OpportunityStage.Lost)))
            .OrderByDescending(o => o.Number).Take(1000).ToListAsync(cancellationToken);

    public Task<Opportunity?> GetOpportunityAsync(Guid id, bool track, CancellationToken cancellationToken)
    {
        var query = db.Opportunities.Include(o => o.History).Where(o => o.Id == id);
        return (track ? query : query.AsNoTracking()).FirstOrDefaultAsync(cancellationToken);
    }

    public void Add(Opportunity opportunity) => db.Opportunities.Add(opportunity);

    public async Task<IReadOnlyList<Activity>> ListActivitiesAsync(Guid? leadId, Guid? accountId, Guid? opportunityId, bool openOnly, CancellationToken cancellationToken) =>
        await db.Activities.AsNoTracking()
            .Where(a => (leadId == null || a.LeadId == leadId) && (accountId == null || a.AccountId == accountId) && (opportunityId == null || a.OpportunityId == opportunityId)
                && (!openOnly || a.DoneOn == null))
            .OrderBy(a => a.DoneOn != null).ThenBy(a => a.DueOn).Take(1000).ToListAsync(cancellationToken);

    /// <summary>Tracked: the caller completes it.</summary>
    public Task<Activity?> GetActivityAsync(Guid id, CancellationToken cancellationToken) => db.Activities.FirstOrDefaultAsync(a => a.Id == id, cancellationToken);

    public void Add(Activity activity) => db.Activities.Add(activity);

    public async Task<IReadOnlyList<Ticket>> ListTicketsAsync(Guid? accountId, bool openOnly, CancellationToken cancellationToken) =>
        await db.Tickets.AsNoTracking().Include(t => t.Comments)
            .Where(t => (accountId == null || t.AccountId == accountId) && (!openOnly || t.Status == TicketStatus.Open || t.Status == TicketStatus.InProgress))
            .OrderBy(t => t.DueAt).Take(1000).ToListAsync(cancellationToken);

    public Task<Ticket?> GetTicketAsync(Guid id, bool track, CancellationToken cancellationToken)
    {
        var query = db.Tickets.Include(t => t.Comments).Where(t => t.Id == id);
        return (track ? query : query.AsNoTracking()).FirstOrDefaultAsync(cancellationToken);
    }

    public void Add(Ticket ticket) => db.Tickets.Add(ticket);
}

internal sealed class EfCrmUnitOfWork(CrmDbContext db) : ICrmUnitOfWork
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
            INSERT INTO crm.document_counters (series, last_number) VALUES ({series}, 1)
            ON CONFLICT (series) DO UPDATE SET last_number = crm.document_counters.last_number + 1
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
        var sql = "SELECT 1 FROM " + CrmDbContext.SchemaName + "." + table + " WHERE id = ANY(@ids) ORDER BY id FOR UPDATE";
        await db.Database.ExecuteSqlRawAsync(sql, [new NpgsqlParameter("ids", ids.ToArray())], cancellationToken);
    }
}
