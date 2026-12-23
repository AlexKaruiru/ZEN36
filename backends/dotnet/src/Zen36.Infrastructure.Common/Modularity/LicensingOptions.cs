namespace Zen36.Infrastructure.Common.Modularity;

/// <summary>
/// Dev licence read from configuration ("Licensing" section). Signed entitlements replace this later
/// (plan.md §6); the rest of the code only sees <see cref="ModuleRegistry"/>.
/// </summary>
public static class LicensingOptions
{
    public const string SectionName = "Licensing";

    /// <summary>Module codes; read with <see cref="ConfigurationLists.ReadWholeList"/>, never bound (lists would merge).</summary>
    public const string EnabledModulesPath = SectionName + ":EnabledModules";
}
