using Microsoft.EntityFrameworkCore;
using Npgsql;
using Zen36.Modules.Identity.Application.Interfaces;
using Zen36.Modules.Identity.Domain;
using Zen36.SharedKernel;

namespace Zen36.Modules.Identity.Infrastructure.Repositories.Ef;

internal sealed class EfIdentityRepository(IdentityDbContext db) : IIdentityRepository
{
    public Task<bool> AnyUsersAsync(CancellationToken cancellationToken) => db.Users.AnyAsync(cancellationToken);

    public async Task<IReadOnlyList<AppUser>> ListUsersAsync(CancellationToken cancellationToken) =>
        await db.Users.AsNoTracking().Include(u => u.Roles).OrderBy(u => u.UserName).Take(2000).ToListAsync(cancellationToken);

    public Task<AppUser?> GetUserAsync(Guid id, bool track, CancellationToken cancellationToken)
    {
        var query = db.Users.Include(u => u.Roles).Where(u => u.Id == id);
        return (track ? query : query.AsNoTracking()).FirstOrDefaultAsync(cancellationToken);
    }

    public Task<AppUser?> FindUserAsync(string userNameOrEmail, CancellationToken cancellationToken) =>
        db.Users.AsNoTracking().Include(u => u.Roles).FirstOrDefaultAsync(u => u.UserName == userNameOrEmail || u.Email == userNameOrEmail, cancellationToken);

    public void Add(AppUser user) => db.Users.Add(user);

    public async Task<IReadOnlyList<Role>> ListRolesAsync(CancellationToken cancellationToken) =>
        await db.Roles.AsNoTracking().Include(r => r.Permissions).OrderBy(r => r.Code).ToListAsync(cancellationToken);

    public Task<Role?> GetRoleAsync(Guid id, bool track, CancellationToken cancellationToken)
    {
        var query = db.Roles.Include(r => r.Permissions).Where(r => r.Id == id);
        return (track ? query : query.AsNoTracking()).FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Role>> FindRolesAsync(IReadOnlyCollection<string> codes, CancellationToken cancellationToken) =>
        await db.Roles.AsNoTracking().Where(r => codes.Contains(r.Code)).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Role>> GetRolesAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) =>
        await db.Roles.AsNoTracking().Include(r => r.Permissions).Where(r => ids.Contains(r.Id)).ToListAsync(cancellationToken);

    public void Add(Role role) => db.Roles.Add(role);

    public Task<UserCredential?> GetCredentialAsync(Guid userId, CancellationToken cancellationToken) =>
        db.Credentials.FirstOrDefaultAsync(c => c.Id == userId, cancellationToken);

    public async Task<IReadOnlyList<UserCredential>> GetCredentialsAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken) =>
        await db.Credentials.AsNoTracking().Where(c => userIds.Contains(c.Id)).ToListAsync(cancellationToken);

    public void Add(UserCredential credential) => db.Credentials.Add(credential);

    public async Task<IReadOnlyList<string>> RecentPasswordHashesAsync(Guid userId, int count, CancellationToken cancellationToken) =>
        await db.PasswordHistory.AsNoTracking().Where(h => h.UserId == userId).OrderByDescending(h => h.ChangedAt).Take(Math.Max(1, count))
            .Select(h => h.PasswordHash).ToListAsync(cancellationToken);

    public void Add(PasswordHistoryEntry entry) => db.PasswordHistory.Add(entry);

    public Task<RefreshToken?> FindRefreshTokenAsync(string tokenHash, CancellationToken cancellationToken) =>
        db.RefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == tokenHash, cancellationToken);

    public async Task<IReadOnlyList<RefreshToken>> ActiveRefreshTokensAsync(Guid userId, Guid? familyId, CancellationToken cancellationToken) =>
        await db.RefreshTokens.Where(t => t.UserId == userId && t.RevokedAt == null && (familyId == null || t.FamilyId == familyId)).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<OrgUnit>> ListOrgUnitsAsync(CancellationToken cancellationToken) =>
        await db.OrgUnits.AsNoTracking().OrderBy(u => u.Code).ToListAsync(cancellationToken);

    public Task<OrgUnit?> GetOrgUnitAsync(Guid id, CancellationToken cancellationToken) => db.OrgUnits.FirstOrDefaultAsync(u => u.Id == id, cancellationToken);

    public void Add(OrgUnit unit) => db.OrgUnits.Add(unit);

    public Task<CompanyDetails?> GetCompanyDetailsAsync(CancellationToken cancellationToken) => db.CompanyDetails.FirstOrDefaultAsync(cancellationToken);

    public void Add(CompanyDetails details) => db.CompanyDetails.Add(details);

    public async Task<IReadOnlyList<UserOrgScope>> GetScopeRowsAsync(Guid userId, CancellationToken cancellationToken) =>
        await db.UserOrgScopes.Where(s => s.UserId == userId).ToListAsync(cancellationToken);

    public void Add(UserOrgScope row) => db.UserOrgScopes.Add(row);

    public void Remove(UserOrgScope row) => db.UserOrgScopes.Remove(row);

    public async Task<DateTimeOffset?> FamilyStartedAtAsync(Guid familyId, CancellationToken cancellationToken) =>
        await db.RefreshTokens.Where(t => t.FamilyId == familyId).MinAsync(t => (DateTimeOffset?)t.CreatedAt, cancellationToken);

    public void Add(RefreshToken token) => db.RefreshTokens.Add(token);

    public void Add(SecurityEvent securityEvent) => db.SecurityEvents.Add(securityEvent);

    public async Task<IReadOnlyList<SecurityEvent>> ListSecurityEventsAsync(
        Guid? userId, DateTimeOffset? from, DateTimeOffset? to, int take, CancellationToken cancellationToken) =>
        await db.SecurityEvents.AsNoTracking()
            .Where(e => (userId == null || e.UserId == userId) && (from == null || e.At >= from) && (to == null || e.At < to))
            .OrderByDescending(e => e.At).Take(take).ToListAsync(cancellationToken);
}

internal sealed class EfIdentityUnitOfWork(IdentityDbContext db) : IIdentityUnitOfWork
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

    public async Task LockAsync<TEntity>(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
        where TEntity : class
    {
        if (ids.Count == 0)
        {
            return;
        }

        // Table name comes from the EF model (never from input); ids are a parameter.
        var table = db.Model.FindEntityType(typeof(TEntity))!.GetTableName();
        var sql = "SELECT 1 FROM " + IdentityDbContext.SchemaName + "." + table + " WHERE id = ANY(@ids) ORDER BY id FOR UPDATE";
        await db.Database.ExecuteSqlRawAsync(sql, [new NpgsqlParameter("ids", ids.ToArray())], cancellationToken);
    }
}
