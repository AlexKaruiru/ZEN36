namespace Zen36.Infrastructure.Common.Modularity;

/// <summary>
/// Dev licence read from configuration ("Licensing" section). Signed entitlements replace this later
/// (plan.md §6); the rest of the code only sees <see cref="ModuleRegistry"/>.
/// </summary>
public sealed class LicensingOptions
{
    public const string SectionName = "Licensing";

    public string[] EnabledModules { get; init; } = [];
}
