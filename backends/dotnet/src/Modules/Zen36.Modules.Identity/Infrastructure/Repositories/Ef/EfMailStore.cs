using Microsoft.EntityFrameworkCore;
using Zen36.Modules.Identity.Application.Interfaces;
using Zen36.Modules.Identity.Application.Services;
using Zen36.Modules.Identity.Domain;

namespace Zen36.Modules.Identity.Infrastructure.Repositories.Ef;

internal sealed class EfMailStore(IdentityDbContext db) : IMailStore
{
    public void Add(MailMessage message) => db.MailMessages.Add(message);

    public async Task<IReadOnlyList<MailDto>> ListAsync(string? reference, string? sender, int take, CancellationToken cancellationToken) =>
        await db.MailMessages.AsNoTracking()
            .Where(m => (reference == null || m.Reference == reference) && (sender == null || m.CreatedBy == sender))
            .OrderByDescending(m => m.CreatedAt).Take(take)
            .Select(m => new MailDto(m.Id, m.To, m.Subject, m.Body, m.Reference, m.FileName, m.Status, m.Attempts, m.LastError, m.CreatedBy, m.CreatedAt, m.SentAt))
            .ToListAsync(cancellationToken);

    public Task<MailMessage?> GetAsync(Guid id, CancellationToken cancellationToken) => db.MailMessages.FirstOrDefaultAsync(m => m.Id == id, cancellationToken);

    public async Task<MailMessage?> ClaimDueAsync(DateTimeOffset now, DateTimeOffset until, CancellationToken cancellationToken)
    {
        while (true)
        {
            var id = await db.MailMessages.Where(m => m.Status == MailStatus.Queued && m.NextAttemptAt <= now)
                .OrderBy(m => m.NextAttemptAt).Select(m => (Guid?)m.Id).FirstOrDefaultAsync(cancellationToken);
            if (id is null)
            {
                return null;
            }

            // Two copies of the API may find the same one: only one of them changes the row.
            var mine = await db.MailMessages.Where(m => m.Id == id && m.Status == MailStatus.Queued && m.NextAttemptAt <= now)
                .ExecuteUpdateAsync(s => s.SetProperty(m => m.NextAttemptAt, until).SetProperty(m => m.Attempts, m => m.Attempts + 1), cancellationToken);
            if (mine == 1)
            {
                return await db.MailMessages.FirstAsync(m => m.Id == id, cancellationToken);
            }
        }
    }
}
