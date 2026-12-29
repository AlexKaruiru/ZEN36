using Microsoft.EntityFrameworkCore;
using Zen36.Modules.Identity.Application.Services;
using Zen36.Modules.Identity.Domain;

namespace Zen36.Modules.Identity.Infrastructure.Repositories.Ef;

internal sealed class EfAppStore(IdentityDbContext db) : IAppStore
{
    public async Task<IReadOnlyList<ConnectedApp>> ListAsync(CancellationToken cancellationToken) =>
        await db.ConnectedApps.AsNoTracking().OrderByDescending(a => a.CreatedAt).Take(500).ToListAsync(cancellationToken);

    public Task<ConnectedApp?> GetAsync(Guid id, CancellationToken cancellationToken) => db.ConnectedApps.FirstOrDefaultAsync(a => a.Id == id, cancellationToken);

    public async Task<IReadOnlyList<AppKey>> KeysAsync(IReadOnlyCollection<Guid> appIds, CancellationToken cancellationToken) =>
        await db.AppKeys.Where(k => appIds.Contains(k.AppId)).OrderByDescending(k => k.CreatedAt).ToListAsync(cancellationToken);

    public Task<AppKey?> FindKeyAsync(string prefix, CancellationToken cancellationToken) => db.AppKeys.FirstOrDefaultAsync(k => k.Prefix == prefix, cancellationToken);

    public void Add(ConnectedApp app) => db.ConnectedApps.Add(app);

    public void Add(AppKey key) => db.AppKeys.Add(key);
}
