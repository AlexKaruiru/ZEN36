using System.Net;
using System.Security.Cryptography;
using System.Text;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Identity.Domain;

public static class AppErrors
{
    public static readonly Error Invalid = Error.Validation(
        "iam.app_invalid", "An app needs a code of 2 to 30 letters, digits, _ or -, a name of at most 100, a contact of at most 200 and 1 to 6000 requests a minute.");

    public static readonly Error RoleTooWide = Error.Validation("iam.app_role_too_wide", "An app cannot have a role that may do everything. Make a role with only what it needs.");

    public static readonly Error NotApproved = Error.Rule("iam.app_not_approved", "Someone else must approve the app before it gets a key.");

    public static readonly Error TooManyKeys = Error.Rule("iam.app_too_many_keys", "Two keys work already. Withdraw one first.");

    public static readonly Error ValidDays = Error.Validation("iam.app_key_days", "A key works for 1 to 730 days.");

    public static Error Address(string value) => Error.Validation("iam.app_address_invalid", $"{value} is not an address or range, such as 41.90.1.7 or 10.0.0.0/8 (at most 20).");

    public static Error NotFound(Guid id) => Error.NotFound("iam.app_not_found", $"App {id} was not found.");

    public static Error KeyNotFound(Guid id) => Error.NotFound("iam.app_key_not_found", $"Key {id} was not found.");

    public static Error Exists(string code) => Error.Conflict("iam.app_exists", $"App {code} already exists.");
}

/// <summary>
/// An outside system that calls the API with a key of its own ("core.app", maker-checker). It may do what its role says, less
/// what only people may do. The role is chosen once: another role is another app.
/// </summary>
public sealed class ConnectedApp : ApprovableEntity
{
    public const string RecordType = "core.app";

    public const int MaxLiveKeys = 2;

    private ConnectedApp() { } // EF Core

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public string? Contact { get; private set; }

    public Guid RoleId { get; private set; }

    public int RequestsPerMinute { get; private set; }

    /// <summary>Addresses and ranges, comma separated. Null: from anywhere.</summary>
    public string? AllowedAddresses { get; private set; }

    public bool IsDisabled { get; private set; }

    /// <summary>No user name can have a colon, so this is never a person.</summary>
    public string SignsAs => "app:" + Code.ToLowerInvariant();

    public IReadOnlyList<string> Addresses => AllowedAddresses?.Split(',') ?? [];

    public bool MayCall => Status == ApprovalStatus.Approved && !IsDisabled && !IsDeleted;

    public static Result<ConnectedApp> Create(string code, string name, string? contact, Role role, int requestsPerMinute, IReadOnlyList<string>? addresses)
    {
        if (!IdentityErrors.Code(code, 2, 30, "_-"))
        {
            return AppErrors.Invalid;
        }

        if (role.ActivePermissions.Contains(Role.AllPermissions))
        {
            return AppErrors.RoleTooWide;
        }

        var app = new ConnectedApp { Code = code.Trim().ToUpperInvariant(), RoleId = role.Id };
        var changed = app.Change(name, contact, requestsPerMinute, addresses);
        return changed.IsFailure ? changed.Error : app;
    }

    public Result Change(string name, string? contact, int requestsPerMinute, IReadOnlyList<string>? addresses)
    {
        if (!IdentityErrors.Required(name, 100) || contact?.Trim().Length > 200 || requestsPerMinute is < 1 or > 6000)
        {
            return AppErrors.Invalid;
        }

        var wanted = (addresses ?? []).Select(a => a.Trim()).Where(a => a.Length > 0).Distinct().ToList();
        if (wanted.FirstOrDefault(a => Range(a) is null) is { } wrong)
        {
            return AppErrors.Address(wrong);
        }

        if (wanted.Count > 20)
        {
            return AppErrors.Address(wanted[20]);
        }

        Name = name.Trim();
        Contact = string.IsNullOrWhiteSpace(contact) ? null : contact.Trim();
        RequestsPerMinute = requestsPerMinute;
        AllowedAddresses = wanted.Count == 0 ? null : string.Join(',', wanted);
        return Result.Success();
    }

    public void SetActive(bool active) => IsDisabled = !active;

    public bool MayCallFrom(string? address) =>
        AllowedAddresses is null || (IPAddress.TryParse(address, out var ip) && Addresses.Any(a => Range(a)?.Contains(ip) == true));

    /// <summary>What only a person may do: approve, close a period, manage users and settings.</summary>
    public static bool IsForPeople(string permission) =>
        permission.StartsWith("core.", StringComparison.Ordinal) || permission.EndsWith(".approve", StringComparison.Ordinal)
        || permission is Role.AllPermissions or "fin.periods.close";

    private static IPNetwork? Range(string text)
    {
        if (text.Contains('/'))
        {
            return IPNetwork.TryParse(text, out var range) ? range : null;
        }

        // Four numbers or IPv6 only: "1" is an address for .NET, but surely a typing mistake.
        return IPAddress.TryParse(text, out var one) && (text.Contains(':') || text.Count(c => c == '.') == 3) ? new IPNetwork(one, one.GetAddressBytes().Length * 8) : null;
    }
}

/// <summary>A key of an app: only its hash is kept. It is withdrawn, never deleted.</summary>
public sealed class AppKey : Entity
{
    public const string Mark = "zen36_";

    private AppKey() { } // EF Core

    public Guid AppId { get; private set; }

    public string Prefix { get; private set; } = string.Empty;

    public string KeyHash { get; private set; } = string.Empty;

    public string CreatedBy { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset ExpiresAt { get; private set; }

    public string? RevokedBy { get; private set; }

    public DateTimeOffset? RevokedAt { get; private set; }

    public DateTimeOffset? LastUsedAt { get; private set; }

    public string? LastAddress { get; private set; }

    /// <summary>"zen36_" + 12 characters that may be shown + "_" + 256 random bits.</summary>
    public static (AppKey Row, string Key) Create(Guid appId, string createdBy, int validDays, DateTimeOffset now)
    {
        var prefix = Mark + RandomNumberGenerator.GetHexString(12, lowercase: true);
        var key = prefix + "_" + RandomNumberGenerator.GetHexString(64, lowercase: true);
        return (new AppKey { AppId = appId, Prefix = prefix, KeyHash = Hash(key), CreatedBy = createdBy, CreatedAt = now, ExpiresAt = now.AddDays(validDays) }, key);
    }

    /// <summary>The key is random and long, so a plain hash is enough (unlike a password).</summary>
    public static string Hash(string key) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(key)));

    public static string? PrefixOf(string key) => key.StartsWith(Mark, StringComparison.Ordinal) && key.Length == Mark.Length + 12 + 1 + 64 ? key[..(Mark.Length + 12)] : null;

    public bool Works(DateTimeOffset now) => RevokedAt is null && now < ExpiresAt;

    public void Revoke(string by, DateTimeOffset now)
    {
        RevokedBy ??= by;
        RevokedAt ??= now;
    }

    /// <summary>Written at most once a minute.</summary>
    public bool Used(string? address, DateTimeOffset now)
    {
        if (LastUsedAt is { } last && now - last < TimeSpan.FromMinutes(1) && LastAddress == address)
        {
            return false;
        }

        LastUsedAt = now;
        LastAddress = address;
        return true;
    }
}
