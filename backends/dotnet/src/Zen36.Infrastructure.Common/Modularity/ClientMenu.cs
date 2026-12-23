using Microsoft.Extensions.Configuration;

namespace Zen36.Infrastructure.Common.Modularity;

/// <summary>One module as the menu shows it. Screens: the only menu entries this client sees, in order; null = all.</summary>
public sealed record MenuModule(IModule Module, IReadOnlyList<string>? Screens);

/// <summary>
/// How this client's menu looks ("Menu" section), on top of the licence, which decides the modules:
/// <code>
/// "Menu": {
///   "Order": [ "proc", "fin" ],
///   "Screens": { "fin": [ "/ledger/accounts", "/ledger/journals/new" ] }
/// }
/// </code>
/// Order: these modules first, the rest after them as usual, core last unless listed. Screens: addresses from the
/// frontend's lib/screens.ts. This only shapes the menu; who may do what is still decided by licence and permissions.
/// </summary>
public sealed class ClientMenu
{
    public const string SectionName = "Menu";

    private ClientMenu(IReadOnlyList<MenuModule> modules) => Modules = modules;

    public IReadOnlyList<MenuModule> Modules { get; }

    /// <param name="known">Every module code of the product: a wrong code is a typing mistake and stops the start.</param>
    public static ClientMenu Read(IConfiguration configuration, IReadOnlyList<IModule> enabled, IEnumerable<string> known)
    {
        var codes = known.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var order = (configuration.ReadWholeList($"{SectionName}:Order") ?? []).ToList();
        var screens = configuration.GetSection($"{SectionName}:Screens").GetChildren().Select(c => c.Key).ToList();
        ModuleCodes.Check(order, codes, $"{SectionName}:Order");
        ModuleCodes.Check(screens, codes, $"{SectionName}:Screens");

        int Place(IModule m)
        {
            var i = order.FindIndex(c => string.Equals(c, m.Code, StringComparison.OrdinalIgnoreCase));
            return i >= 0 ? i : m.AlwaysOn ? int.MaxValue : order.Count;
        }

        return new ClientMenu([.. enabled.OrderBy(Place).Select(m => new MenuModule(m, configuration.ReadWholeList($"{SectionName}:Screens:{m.Code}")))]);
    }
}

internal static class ModuleCodes
{
    public static void Check(IEnumerable<string> codes, IReadOnlySet<string> known, string setting)
    {
        var wrong = codes.Where(c => !known.Contains(c)).ToList();
        if (wrong.Count > 0)
        {
            throw new InvalidOperationException($"{setting}: unknown module {string.Join(", ", wrong)}. Known: {string.Join(", ", known.Order(StringComparer.Ordinal))}.");
        }
    }
}
