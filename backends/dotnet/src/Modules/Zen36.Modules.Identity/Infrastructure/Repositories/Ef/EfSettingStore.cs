using Microsoft.EntityFrameworkCore;
using Zen36.Modules.Identity.Application.Interfaces;
using Zen36.Modules.Identity.Domain;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Identity.Infrastructure.Repositories.Ef;

internal sealed class EfSettingStore(IdentityDbContext db) : ISettingStore
{
    public async Task<IReadOnlyList<SettingChange>> AppliedAsync(CancellationToken cancellationToken) =>
        await db.SettingChanges.AsNoTracking().Where(c => c.Status == ApprovalStatus.Approved)
            .GroupBy(c => c.Key).Select(g => g.OrderByDescending(c => c.VerifiedAt).First()).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<SettingChange>> WaitingAsync(CancellationToken cancellationToken) =>
        await db.SettingChanges.Where(c => c.Status == ApprovalStatus.Pending).ToListAsync(cancellationToken);

    public Task<SettingChange?> GetAsync(Guid id, CancellationToken cancellationToken) => db.SettingChanges.FirstOrDefaultAsync(c => c.Id == id, cancellationToken);

    public async Task<IReadOnlyList<SettingChange>> HistoryAsync(string? key, int take, CancellationToken cancellationToken) =>
        await db.SettingChanges.AsNoTracking().Where(c => key == null || c.Key == key).OrderByDescending(c => c.CreatedAt).ThenBy(c => c.Key).Take(take).ToListAsync(cancellationToken);

    public void Add(SettingChange change) => db.SettingChanges.Add(change);

    public void Remove(SettingChange change) => db.SettingChanges.Remove(change);
}
