namespace Zen36.Infrastructure.Common.Modularity;

/// <summary>The modules switched on for this installation.</summary>
public sealed class ModuleRegistry(IReadOnlyList<IModule> enabled)
{
    public IReadOnlyList<IModule> Enabled { get; } = enabled;

    public bool IsEnabled(string code) => Enabled.Any(m => string.Equals(m.Code, code, StringComparison.OrdinalIgnoreCase));
}
