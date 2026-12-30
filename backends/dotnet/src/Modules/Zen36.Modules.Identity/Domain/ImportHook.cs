using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Identity.Domain;

public static class HookErrors
{
    public static readonly Error Invalid = Error.Validation("iam.hook_invalid", "A webhook needs a name of at most 100 characters and a list to fill; the list cannot change later.");

    public static readonly Error TooMany = Error.Rule("iam.hook_too_many", $"An app has at most {ImportHook.MaxPerApp} webhooks.");

    public static readonly Error Body = Error.Validation("iam.hook_body", "Send JSON of at most 1 MB.");

    public static readonly Error Key = Error.Validation("iam.hook_key", "The Idempotency-Key is at most 100 characters.");

    public static readonly Error ListForbidden = Error.Forbidden("iam.hook_list_forbidden", "You may not add records to this list.");

    public static readonly Error NotWaiting = Error.Rule("iam.hook_not_waiting", "This delivery is saved, dismissed or being worked on.");

    public static Error NotAllowed(string permission) => Error.Rule("iam.hook_not_allowed", $"The role of this app does not have {permission}, so it cannot fill this list.");

    public static Error Field(string why) => Error.Validation("iam.hook_field", why);

    public static Error NotFound(Guid id) => Error.NotFound("iam.hook_not_found", $"Webhook {id} was not found.");

    public static Error DeliveryNotFound(Guid id) => Error.NotFound("iam.hook_delivery_not_found", $"Delivery {id} was not found.");
}

/// <param name="From">Where it is in a record: names and list places with dots between them.</param>
/// <param name="Value">Used when nothing is found there.</param>
public sealed record ImportHookField(string Field, string? From, string? Value);

/// <summary>Takes what another system sends in its own words into one of our lists. It is part of a connected app: only its keys work.</summary>
public sealed class ImportHook : AuditableEntity
{
    public const int MaxPerApp = 50;

    private const int MaxPath = 200;

    private ImportHook() { } // EF Core

    public Guid AppId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    /// <summary>Code in contracts/imports.json.</summary>
    public string Target { get; private set; } = string.Empty;

    /// <summary>Null: the whole body.</summary>
    public string? RowsAt { get; private set; }

    public string FieldsJson { get; private set; } = "[]";

    public bool IsActive { get; private set; } = true;

    public IReadOnlyList<ImportHookField> Fields => JsonSerializer.Deserialize<List<ImportHookField>>(FieldsJson, JsonSerializerOptions.Web)!;

    public static Result<ImportHook> Create(Guid appId, string? name, ImportTargetInfo target, string? rowsAt, IReadOnlyList<ImportHookField>? fields, bool isActive)
    {
        var hook = new ImportHook { AppId = appId, Target = target.Code };
        var changed = hook.Change(name, target, rowsAt, fields, isActive);
        return changed.IsFailure ? changed.Error : hook;
    }

    public Result Change(string? name, ImportTargetInfo target, string? rowsAt, IReadOnlyList<ImportHookField>? fields, bool isActive)
    {
        if (!IdentityErrors.Required(name, 100) || target.Code != Target)
        {
            return HookErrors.Invalid;
        }

        var checkedFields = CheckFields(target, rowsAt, fields);
        if (checkedFields.IsFailure)
        {
            return checkedFields.Error;
        }

        Name = name!.Trim();
        RowsAt = Text(rowsAt);
        FieldsJson = JsonSerializer.Serialize(checkedFields.Value, JsonSerializerOptions.Web);
        IsActive = isActive;
        return Result.Success();
    }

    /// <summary>Known fields, each once, each with a place or a value, and none missing that the list needs.</summary>
    public static Result<IReadOnlyList<ImportHookField>> CheckFields(ImportTargetInfo target, string? rowsAt, IReadOnlyList<ImportHookField>? fields)
    {
        var used = (fields ?? []).Select(f => new ImportHookField(f.Field ?? string.Empty, Text(f.From), Text(f.Value))).Where(f => f.From is not null || f.Value is not null).ToList();
        if (used.FirstOrDefault(f => target.Fields.All(t => t.Name != f.Field)) is { } unknown)
        {
            return HookErrors.Field($"The list has no field {unknown.Field}.");
        }

        if (used.GroupBy(f => f.Field).FirstOrDefault(g => g.Count() > 1) is { } twice)
        {
            return HookErrors.Field($"{twice.Key} is there twice.");
        }

        if (used.Select(f => f.From).Append(Text(rowsAt)).FirstOrDefault(p => p is not null && (p.Length > MaxPath || p.Split('.').Any(s => s.Length == 0))) is { } path)
        {
            return HookErrors.Field($"{path[..Math.Min(path.Length, MaxPath)]} is not a place such as customer.name.");
        }

        if (used.FirstOrDefault(f => f.Value?.Length > MaxPath) is { } tooLong)
        {
            return HookErrors.Field($"The value for {tooLong.Field} is longer than {MaxPath} characters.");
        }

        return target.Fields.FirstOrDefault(t => t.Required && used.All(f => f.Field != t.Name)) is { } missing
            ? HookErrors.Field($"{missing.Name} needs a place or a value.")
            : used;
    }

    private static string? Text(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

public enum ImportDeliveryStatus
{
    /// <summary>Being worked on, or cut off while it was.</summary>
    Received,
    Saved,

    /// <summary>Waits for a person: try again or dismiss.</summary>
    Refused,
    Dismissed,
}

/// <summary>One call to a webhook. What was sent is kept only while it can still be of use.</summary>
// Not yet: old rows are never cleaned up.
public sealed class ImportDelivery : Entity
{
    public const int MaxBody = 1_048_576;

    private const int MaxProblems = 50;

    private static readonly TimeSpan CutOff = TimeSpan.FromMinutes(5);

    private ImportDelivery() { } // EF Core

    public ImportDelivery(Guid hookId, string deliveryKey, string body, DateTimeOffset now)
    {
        HookId = hookId;
        DeliveryKey = deliveryKey;
        ReceivedAt = now;
        Start(body, now);
    }

    public Guid HookId { get; private set; }

    /// <summary>The sender's own key, or the hash of the body.</summary>
    public string DeliveryKey { get; private set; } = string.Empty;

    public DateTimeOffset ReceivedAt { get; private set; }

    public ImportDeliveryStatus Status { get; private set; }

    public int Rows { get; private set; }

    public string? Body { get; private set; }

    public string ProblemsJson { get; private set; } = "[]";

    public int Tries { get; private set; }

    public DateTimeOffset TriedAt { get; private set; }

    public string? HandledBy { get; private set; }

    public DateTimeOffset? HandledAt { get; private set; }

    public IReadOnlyList<ImportProblem> Problems => JsonSerializer.Deserialize<List<ImportProblem>>(ProblemsJson, JsonSerializerOptions.Web)!;

    public static string KeyOf(string? idempotencyKey, string body) =>
        string.IsNullOrWhiteSpace(idempotencyKey) ? "sha256:" + Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(body))) : idempotencyKey.Trim();

    public bool Waits(DateTimeOffset now) => Status == ImportDeliveryStatus.Refused || (Status == ImportDeliveryStatus.Received && now - TriedAt > CutOff);

    public void Start(string body, DateTimeOffset now)
    {
        Body = body;
        Status = ImportDeliveryStatus.Received;
        TriedAt = now;
        Tries++;
    }

    public void Finish(int rows, IReadOnlyList<ImportProblem> problems)
    {
        Rows = rows;
        ProblemsJson = JsonSerializer.Serialize(problems.Take(MaxProblems), JsonSerializerOptions.Web);
        Status = problems.Count == 0 ? ImportDeliveryStatus.Saved : ImportDeliveryStatus.Refused;
        Body = problems.Count == 0 ? null : Body;
    }

    public void Dismiss()
    {
        Status = ImportDeliveryStatus.Dismissed;
        Body = null;
    }

    public void HandledByPerson(string by, DateTimeOffset now)
    {
        HandledBy = by;
        HandledAt = now;
    }
}
