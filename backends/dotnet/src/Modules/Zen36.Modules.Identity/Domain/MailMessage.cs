using System.Net.Mail;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Identity.Domain;

public static class MailErrors
{
    public static readonly Error NotSetUp = Error.Validation("iam.mail_not_set_up", "Mail is not set up on the server yet.");

    public static readonly Error NotFailed = Error.Conflict("iam.mail_not_failed", "Only a message that failed can be sent again.");

    public static Error Invalid(string why) => Error.Validation("iam.mail_invalid", why);

    public static Error NotFound(Guid id) => Error.NotFound("iam.mail_not_found", $"Message {id} was not found.");
}

public enum MailStatus
{
    Queued = 1,
    Sent = 2,
    Failed = 3,
}

/// <summary>
/// One e-mail, kept as it was sent: a paper as PDF, or a notice of the system without one. It is sent in the background and tried again when the mail server is away.
/// "Sent" means that the mail server took it, not that anybody read it.
/// </summary>
public sealed class MailMessage : AuditableEntity
{
    public const int MaxRecipients = 10;
    public const int MaxTo = 1000;
    public const int MaxSubject = 200;
    public const int MaxBody = 5000;
    public const int MaxReference = 100;
    public const int MaxFileName = 150;
    public const int MaxError = 500;
    public const int MaxFile = 5 * 1024 * 1024;

    private MailMessage()
    {
    }

    /// <summary>Separated by ", ".</summary>
    public string To { get; private set; } = string.Empty;

    public string? ReplyTo { get; private set; }

    public string Subject { get; private set; } = string.Empty;

    public string Body { get; private set; } = string.Empty;

    /// <summary>The number of the document it is about, to find what was sent for it.</summary>
    public string? Reference { get; private set; }

    public string? FileName { get; private set; }

    public byte[]? File { get; private set; }

    public MailStatus Status { get; private set; }

    public int Attempts { get; private set; }

    public DateTimeOffset NextAttemptAt { get; private set; }

    public string? LastError { get; private set; }

    public DateTimeOffset? SentAt { get; private set; }

    public static Result<MailMessage> Create(string? to, string? subject, string? body, string? reference, string? fileName, byte[] file, string? replyTo, DateTimeOffset now)
    {
        var recipients = (to ?? string.Empty).Split([',', ';', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (recipients.Count is 0 or > MaxRecipients)
        {
            return MailErrors.Invalid($"Give 1 to {MaxRecipients} e-mail addresses.");
        }

        if (recipients.FirstOrDefault(r => !IsAddress(r)) is { } wrong)
        {
            return MailErrors.Invalid($"'{wrong}' is not an e-mail address.");
        }

        var (joined, s, b, r) = (string.Join(", ", recipients), subject?.Trim() ?? string.Empty, body?.Trim() ?? string.Empty, reference?.Trim());
        if (joined.Length > MaxTo || s.Length is 0 or > MaxSubject || b.Length is 0 or > MaxBody || r?.Length > MaxReference)
        {
            return MailErrors.Invalid($"Give a subject of up to {MaxSubject} characters and a message of up to {MaxBody}.");
        }

        if (s.Any(char.IsControl))
        {
            return MailErrors.Invalid("The subject must be one line.");
        }

        if (file.Length > MaxFile || !file.AsSpan().StartsWith("%PDF-"u8))
        {
            return MailErrors.Invalid($"Attach one PDF of up to {MaxFile / 1024 / 1024} MB.");
        }

        var name = new string([.. (fileName ?? string.Empty).Where(c => char.IsLetterOrDigit(c) || c is '.' or '-' or '_' or ' ')]).Trim(' ', '.');
        name = name.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase) ? name[..^4] : name;
        return new MailMessage
        {
            To = joined, Subject = s, Body = b, Reference = string.IsNullOrEmpty(r) ? null : r, File = file,
            FileName = (name.Length == 0 ? "document" : name[..Math.Min(name.Length, MaxFileName - 4)]) + ".pdf",
            ReplyTo = replyTo is not null && IsAddress(replyTo) ? replyTo : null, Status = MailStatus.Queued, NextAttemptAt = now,
        };
    }

    /// <summary>From the system itself, to one person.</summary>
    public static Result<MailMessage> CreateNotice(string to, string subject, string body, DateTimeOffset now) =>
        IsAddress(to) ? new MailMessage { To = to, Subject = subject, Body = body, Status = MailStatus.Queued, NextAttemptAt = now } : MailErrors.Invalid($"'{to}' is not an e-mail address.");

    public void MarkSent(DateTimeOffset now) => (Status, SentAt, LastError) = (MailStatus.Sent, now, null);

    /// <summary>Tries again after 1, 5, 25, ... minutes until <paramref name="maxAttempts"/>; at once final when the address was refused.</summary>
    public void MarkFailed(string error, bool final, int maxAttempts, DateTimeOffset now)
    {
        LastError = error.Length > MaxError ? error[..MaxError] : error;
        Status = final || Attempts >= maxAttempts ? MailStatus.Failed : MailStatus.Queued;
        NextAttemptAt = now.AddMinutes(Math.Pow(5, Math.Clamp(Attempts - 1, 0, 4)));
    }

    public Result Retry(DateTimeOffset now)
    {
        if (Status != MailStatus.Failed)
        {
            return MailErrors.NotFailed;
        }

        (Status, Attempts, NextAttemptAt) = (MailStatus.Queued, 0, now);
        return Result.Success();
    }

    /// <summary>A bare address: "Ann &lt;ann@x.com&gt;" is refused.</summary>
    public static bool IsAddress(string value) =>
        value.Length <= 200 && MailAddress.TryCreate(value, out var a) && a.Address == value && a.Host.Contains('.') && !value.Any(c => char.IsControl(c) || char.IsWhiteSpace(c));
}
