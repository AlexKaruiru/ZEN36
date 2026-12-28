using Microsoft.Extensions.Options;
using Zen36.Modules.Identity.Application.Interfaces;
using Zen36.Modules.Identity.Domain;
using Zen36.SharedKernel;

namespace Zen36.Modules.Identity.Application.Services;

public sealed record MailDto(
    Guid Id, string To, string Subject, string Body, string? Reference, string? FileName, MailStatus Status, int Attempts, string? LastError,
    string CreatedBy, DateTimeOffset CreatedAt, DateTimeOffset? SentAt);

/// <summary>ToFolder: a test installation that writes messages to a folder; nobody receives them. OnlyTo: only these addresses do.</summary>
public sealed record MailSetupDto(bool Ready, bool ToFolder, string? From, string? OnlyTo);

/// <summary>Papers sent by e-mail. The PDF comes from the browser, which made the preview; it is kept with the message.</summary>
public sealed class MailService(
    IMailStore store, IIdentityRepository identity, IIdentityUnitOfWork unitOfWork, IMailTransport transport, ICurrentUser currentUser, IClock clock, IOptionsMonitor<MailOptions> options)
{
    public const string SeeAll = "core.mail.view";

    private static readonly TimeSpan Reserved = TimeSpan.FromMinutes(5);

    public MailSetupDto Setup() => new(options.CurrentValue.IsReady, options.CurrentValue.ToFolder, options.CurrentValue.IsReady ? options.CurrentValue.From : null,
        string.IsNullOrWhiteSpace(options.CurrentValue.OnlyTo) ? null : options.CurrentValue.OnlyTo);

    public async Task<Result<MailDto>> SendAsync(string? to, string? subject, string? body, string? reference, string? fileName, byte[] file, CancellationToken cancellationToken)
    {
        if (!options.CurrentValue.IsReady)
        {
            return MailErrors.NotSetUp;
        }

        // Answers go to the person who sent it, not to the address of the system.
        var sender = currentUser.UserName is { } name ? await identity.FindUserAsync(name.ToLowerInvariant(), cancellationToken) : null;
        var created = MailMessage.Create(to, subject, body, reference, fileName, file, sender?.Email, clock.UtcNow);
        if (created.IsFailure)
        {
            return created.Error;
        }

        store.Add(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return ToDto(created.Value);
    }

    public Task<IReadOnlyList<MailDto>> ListAsync(string? reference, int? take, CancellationToken cancellationToken) =>
        store.ListAsync(string.IsNullOrWhiteSpace(reference) ? null : reference.Trim(), SeesAll ? null : currentUser.UserName ?? string.Empty, Math.Clamp(take ?? 200, 1, 500), cancellationToken);

    public async Task<Result<MailMessage>> GetAsync(Guid id, CancellationToken cancellationToken) =>
        await store.GetAsync(id, cancellationToken) is { } m && (SeesAll || m.CreatedBy == currentUser.UserName) ? m : MailErrors.NotFound(id);

    public async Task<Result<MailDto>> RetryAsync(Guid id, CancellationToken cancellationToken)
    {
        var found = await GetAsync(id, cancellationToken);
        if (found.IsFailure)
        {
            return found.Error;
        }

        var retried = found.Value.Retry(clock.UtcNow);
        if (retried.IsFailure)
        {
            return retried.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return ToDto(found.Value);
    }

    /// <summary>
    /// Sends one message that is due; false when there is none. When the server stops between sending and saving, the message goes
    /// out again after the reservation: better twice than never.
    /// </summary>
    public async Task<bool> SendNextAsync(CancellationToken cancellationToken)
    {
        if (!options.CurrentValue.IsReady || await store.ClaimDueAsync(clock.UtcNow, clock.UtcNow + Reserved, cancellationToken) is not { } message)
        {
            return false;
        }

        try
        {
            var company = (await identity.ListOrgUnitsAsync(cancellationToken)).FirstOrDefault(u => u.Kind == OrgUnitKind.Company);
            await transport.SendAsync(message, company?.Name, cancellationToken);
            message.MarkSent(clock.UtcNow);
        }
        catch (Exception e) when (!cancellationToken.IsCancellationRequested)
        {
            // Refused: our own words name the address. Otherwise the cause ("connection refused") is in the innermost one.
            message.MarkFailed(e is MailRefusedException ? e.Message : e.GetBaseException().Message, e is MailRefusedException, options.CurrentValue.MaxAttempts, clock.UtcNow);
        }

        await unitOfWork.SaveChangesAsync(CancellationToken.None); // sent is sent, also while the API stops
        return true;
    }

    private bool SeesAll => currentUser.HasPermission(SeeAll);

    private static MailDto ToDto(MailMessage m) =>
        new(m.Id, m.To, m.Subject, m.Body, m.Reference, m.FileName, m.Status, m.Attempts, m.LastError, m.CreatedBy, m.CreatedAt, m.SentAt);
}
