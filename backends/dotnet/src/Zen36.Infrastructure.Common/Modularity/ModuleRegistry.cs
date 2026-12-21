namespace Zen36.Infrastructure.Common.Modularity;

/// <summary>The modules switched on for this installation.</summary>
public sealed class ModuleRegistry(IReadOnlyList<IModule> enabled)
{
    public IReadOnlyList<IModule> Enabled { get; } = enabled;

    /// <summary>Every permission of the switched-on modules: what roles may grant and tokens may carry.</summary>
    public IReadOnlySet<string> Permissions { get; } = enabled.SelectMany(m => m.Permissions).ToHashSet(StringComparer.Ordinal);

    public bool IsEnabled(string code) => Enabled.Any(m => string.Equals(m.Code, code, StringComparison.OrdinalIgnoreCase));
}
