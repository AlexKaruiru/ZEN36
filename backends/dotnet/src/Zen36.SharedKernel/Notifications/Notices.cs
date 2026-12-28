namespace Zen36.SharedKernel.Notifications;

/// <summary>Something that happened and that one person should hear about at once.</summary>
/// <param name="Kind">e.g. "ticket.assigned"; the frontend has the words.</param>
/// <param name="Key">The same for the same news: it is told once.</param>
/// <param name="Permission">Only told to a user who has it.</param>
public sealed record Notice(string Kind, string Key, string User, string Permission, string Number, string? Name, string Path, string? Actor, string? Remarks);

/// <summary>A module whose own log says what happened registers one. Runs in the background every few seconds.</summary>
public interface INoticeSource
{
    /// <summary>Everything since then; what was told already may be in it again.</summary>
    Task<IReadOnlyList<Notice>> SinceAsync(DateTimeOffset since, CancellationToken cancellationToken);
}
