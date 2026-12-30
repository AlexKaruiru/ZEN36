using Microsoft.EntityFrameworkCore;
using Zen36.Modules.Identity.Application.Services;
using Zen36.Modules.Identity.Domain;

namespace Zen36.Modules.Identity.Infrastructure.Repositories.Ef;

internal sealed class EfHookStore(IdentityDbContext db) : IHookStore
{
    public async Task<IReadOnlyList<ImportHook>> ListAsync(Guid appId, CancellationToken cancellationToken) =>
        await db.ImportHooks.AsNoTracking().Where(h => h.AppId == appId).OrderBy(h => h.Name).ToListAsync(cancellationToken);

    public Task<ImportHook?> GetAsync(Guid id, CancellationToken cancellationToken) => db.ImportHooks.FirstOrDefaultAsync(h => h.Id == id, cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, int>> RefusedAsync(IReadOnlyCollection<Guid> hookIds, CancellationToken cancellationToken) =>
        await db.ImportDeliveries.Where(d => hookIds.Contains(d.HookId) && d.Status == ImportDeliveryStatus.Refused).GroupBy(d => d.HookId)
            .ToDictionaryAsync(g => g.Key, g => g.Count(), cancellationToken);

    public async Task<IReadOnlyList<ImportDelivery>> DeliveriesAsync(Guid hookId, ImportDeliveryStatus? status, CancellationToken cancellationToken) =>
        await db.ImportDeliveries.AsNoTracking().Where(d => d.HookId == hookId && (status == null || d.Status == status))
            .OrderByDescending(d => d.ReceivedAt).Take(200).ToListAsync(cancellationToken);

    public Task<ImportDelivery?> DeliveryAsync(Guid id, CancellationToken cancellationToken) => db.ImportDeliveries.FirstOrDefaultAsync(d => d.Id == id, cancellationToken);

    public Task<Guid?> DeliveryIdAsync(Guid hookId, string deliveryKey, CancellationToken cancellationToken) =>
        db.ImportDeliveries.Where(d => d.HookId == hookId && d.DeliveryKey == deliveryKey).Select(d => (Guid?)d.Id).FirstOrDefaultAsync(cancellationToken);

    public void Add(ImportHook hook) => db.ImportHooks.Add(hook);

    public void Add(ImportDelivery delivery) => db.ImportDeliveries.Add(delivery);
}
