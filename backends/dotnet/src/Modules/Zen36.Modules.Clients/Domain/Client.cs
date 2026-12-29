using System.Text.RegularExpressions;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Clients.Domain;

public static class ClientErrors
{
    public static readonly Error Changed = Error.Conflict("clients.changed_meanwhile", "Someone else saved this client meanwhile. Open it again and repeat your change.");

    public static Error Invalid(string message) => Error.Validation("clients.invalid", message);

    public static Error Exists(string code) => Error.Conflict("clients.exists", $"Client {code} already exists.");

    public static Error NotFound(Guid id) => Error.NotFound("clients.not_found", $"Client {id} was not found.");

    public static Error Incomplete(IEnumerable<string> missing) => Error.Rule("clients.incomplete", $"Still missing: {string.Join(", ", missing)}.");
}

/// <summary>One client of ours and the newest version of its setup. Every save is a version that stays.</summary>
public sealed partial class Client : AuditableEntity
{
    private Client() { } // EF Core

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public ClientStage Stage { get; private set; }

    /// <summary>Counts the saves; two people saving at once: the second is refused.</summary>
    public int Version { get; private set; }

    public string SetupJson { get; private set; } = "{}";

    public static Result<Client> Create(string? code, string? name)
    {
        var client = new Client { Code = code?.Trim().ToUpperInvariant() ?? string.Empty };
        return CodePattern().IsMatch(client.Code) && NameFits(name)
            ? client
            : ClientErrors.Invalid("A client needs a code of 2 to 20 letters, digits, _ or - and a name of up to 200 characters.");
    }

    public Result<ClientVersion> Save(string? name, ClientStage stage, string setupJson, string? note, string by, DateTimeOffset at)
    {
        if (!NameFits(name) || note?.Trim().Length > 500)
        {
            return ClientErrors.Invalid("A client needs a name of up to 200 characters; a note has at most 500.");
        }

        (Name, Stage, SetupJson) = (name!.Trim(), stage, setupJson);
        Version++;
        return new ClientVersion(Id, Version, Name, stage, setupJson, string.IsNullOrWhiteSpace(note) ? null : note.Trim(), by, at);
    }

    private static bool NameFits(string? name) => name?.Trim().Length is > 0 and <= 200;

    [GeneratedRegex("^[A-Z0-9_-]{2,20}$")]
    private static partial Regex CodePattern();
}

/// <summary>What was saved, by whom and why. Never changed.</summary>
public sealed class ClientVersion : Entity
{
    private ClientVersion() { } // EF Core

    internal ClientVersion(Guid clientId, int number, string name, ClientStage stage, string setupJson, string? note, string savedBy, DateTimeOffset savedAt) =>
        (ClientId, Number, Name, Stage, SetupJson, Note, SavedBy, SavedAt) = (clientId, number, name, stage, setupJson, note, savedBy, savedAt);

    public Guid ClientId { get; private set; }

    public int Number { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public ClientStage Stage { get; private set; }

    public string SetupJson { get; private set; } = "{}";

    public string? Note { get; private set; }

    public string SavedBy { get; private set; } = string.Empty;

    public DateTimeOffset SavedAt { get; private set; }
}
