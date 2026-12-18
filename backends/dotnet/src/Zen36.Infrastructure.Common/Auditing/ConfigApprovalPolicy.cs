using Microsoft.Extensions.Options;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Infrastructure.Common.Auditing;

/// <summary>
/// appsettings section "Approvals", set per module (same codes as Licensing), with optional per-record overrides:
/// <code>
/// "Approvals": {
///   "RequiredByDefault": true,
///   "Modules": {
///     "fin": { "Required": true, "Records": { "tax_code": false } },
///     "inv": { "Required": false }
///   }
/// }
/// </code>
/// Lookup for "fin.tax_code": the record override in "fin", else "fin"'s Required, else RequiredByDefault
/// (true: the safe default). Read on every call, so an edited appsettings file applies without a restart.
/// Records already Pending stay Pending until decided.
/// </summary>
public sealed class ApprovalOptions
{
    public const string SectionName = "Approvals";

    public bool RequiredByDefault { get; set; } = true;

    public Dictionary<string, ModuleApprovalOptions> Modules { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

public sealed class ModuleApprovalOptions
{
    /// <summary>Null: use RequiredByDefault.</summary>
    public bool? Required { get; set; }

    public Dictionary<string, bool> Records { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

public sealed class ConfigApprovalPolicy(IOptionsMonitor<ApprovalOptions> options) : IApprovalPolicy
{
    public bool IsRequired(string recordType)
    {
        var current = options.CurrentValue;
        var dot = recordType.IndexOf('.');
        var module = dot > 0 ? recordType[..dot] : recordType;
        var record = dot > 0 ? recordType[(dot + 1)..] : string.Empty;

        // Config binding may replace the dictionaries, losing the comparer: match case-insensitively by hand.
        var settings = Find(current.Modules, module);
        if (settings is null)
        {
            return current.RequiredByDefault;
        }

        foreach (var (key, required) in settings.Records)
        {
            if (string.Equals(key, record, StringComparison.OrdinalIgnoreCase))
            {
                return required;
            }
        }

        return settings.Required ?? current.RequiredByDefault;
    }

    private static ModuleApprovalOptions? Find(Dictionary<string, ModuleApprovalOptions> modules, string module)
    {
        foreach (var (key, value) in modules)
        {
            if (string.Equals(key, module, StringComparison.OrdinalIgnoreCase))
            {
                return value;
            }
        }

        return null;
    }
}
