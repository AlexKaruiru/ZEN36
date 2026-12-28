using Zen36.Modules.Identity.Domain;

namespace Zen36.Modules.Identity.Application.Interfaces;

public interface IMailStore
{
    void Add(MailMessage message);

    /// <summary>Newest first, without the files. <paramref name="sender"/>: only what this user sent.</summary>
    Task<IReadOnlyList<Services.MailDto>> ListAsync(string? reference, string? sender, int take, CancellationToken cancellationToken);

    /// <summary>Tracked, with the file.</summary>
    Task<MailMessage?> GetAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>The next message to send, reserved for the caller until <paramref name="until"/>; null when none is due.</summary>
    Task<MailMessage?> ClaimDueAsync(DateTimeOffset now, DateTimeOffset until, CancellationToken cancellationToken);
}

public interface IMailTransport
{
    /// <exception cref="MailRefusedException">Trying again is of no use.</exception>
    Task SendAsync(MailMessage message, string? fromName, CancellationToken cancellationToken);
}

public sealed class MailRefusedException(string message, Exception inner) : Exception(message, inner);
