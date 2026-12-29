namespace Zen36.Infrastructure.Common.Modularity;

/// <summary>Every module the product has, switched on here or not, with the codes of those it needs.</summary>
public sealed record ModuleCatalog(IReadOnlyList<CatalogModule> Modules);

public sealed record CatalogModule(string Code, string Name, bool AlwaysOn, IReadOnlyList<string> Needs);

/// <summary>The modules switched on for this installation.</summary>
public sealed class ModuleRegistry(IReadOnlyList<IModule> enabled)
{
    public IReadOnlyList<IModule> Enabled { get; } = enabled;

    /// <summary>Every permission of the switched-on modules: what roles may grant and tokens may carry.</summary>
    public IReadOnlySet<string> Permissions { get; } = enabled.SelectMany(m => m.Permissions).ToHashSet(StringComparer.Ordinal);

    public bool IsEnabled(string code) => Enabled.Any(m => string.Equals(m.Code, code, StringComparison.OrdinalIgnoreCase));
}
