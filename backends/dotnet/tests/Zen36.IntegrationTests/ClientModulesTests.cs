using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace Zen36.IntegrationTests;

/// <summary>
/// A client gets only some modules: the backend must start with any module plus just what it needs (modules/*.json), refuse
/// a set that cannot work with a clear message, and serve that client's menu. No database is touched.
/// </summary>
public sealed class ClientModulesTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static readonly Dictionary<string, string[]> DependsOn = ReadManifests();

    public static TheoryData<string> Modules => [.. DependsOn.Keys.Where(c => c != "core").Order(StringComparer.Ordinal)];

    private static Dictionary<string, string[]> ReadManifests()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(dir!.FullName, "modules", "core.json")))
        {
            dir = dir.Parent;
        }

        return Directory.GetFiles(Path.Combine(dir.FullName, "modules"), "*.json").Select(f => JsonDocument.Parse(File.ReadAllText(f)).RootElement)
            .ToDictionary(m => m.GetProperty("code").GetString()!, m => m.GetProperty("dependsOn").EnumerateArray().Select(d => d.GetString()!).ToArray());
    }

    private static WebApplicationFactory<Program> Client(string[] modules, params (string Key, string Value)[] settings) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseEnvironment("Development"); // checks at start that every service can be made
            b.UseSetting("ConnectionStrings:Zen36", "Host=127.0.0.1;Port=1;Database=none;Username=none");
            b.UseSetting("Database:MigrateOnStartup", "false");
            b.UseSetting("Reporting:SchedulerEnabled", "false");
            foreach (var (code, i) in modules.Select((c, i) => (c, i)))
            {
                b.UseSetting($"Licensing:EnabledModules:{i}", code);
            }

            foreach (var (key, value) in settings)
            {
                b.UseSetting(key, value);
            }
        });

    private static async Task<List<(string Code, string? Screens)>> MenuOf(WebApplicationFactory<Program> factory)
    {
        var list = await factory.CreateClient().GetFromJsonAsync<JsonElement>("/api/v1/system/modules", Ct);
        return [.. list.EnumerateArray().Select(m => (m.GetProperty("code").GetString()!,
            m.GetProperty("screens") is { ValueKind: JsonValueKind.Array } s ? string.Join(",", s.EnumerateArray().Select(x => x.GetString())) : null))];
    }

    [Theory]
    [MemberData(nameof(Modules))]
    public async Task Each_module_starts_with_only_what_it_needs(string code)
    {
        var wanted = new HashSet<string> { code };
        while (wanted.SelectMany(c => DependsOn[c]).Any(wanted.Add))
        {
        }

        await using var factory = Client([.. wanted.Where(c => c != "core")]);
        Assert.Equal(wanted.Append("core").Distinct().Order(StringComparer.Ordinal), (await MenuOf(factory)).Select(m => m.Code).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task A_school_gets_its_modules_order_and_menu_entries_and_nothing_else()
    {
        await using var factory = Client(["fin", "hr", "edu"], ("Menu:Order:0", "edu"), ("Menu:Order:1", "fin"),
            ("Menu:Screens:fin:0", "/ledger/journals/new"), ("Menu:Screens:fin:1", "/ledger/accounts"));
        Assert.Equal([("edu", null), ("fin", "/ledger/journals/new,/ledger/accounts"), ("hr", null), ("core", null)], await MenuOf(factory));
        Assert.Equal(HttpStatusCode.NotFound, (await factory.CreateClient().GetAsync("/api/v1/inv/items", Ct)).StatusCode); // not bought: no API either
    }

    [Fact]
    public async Task A_module_without_one_it_needs_is_refused_by_name()
    {
        await using var factory = Client(["fin", "proc"]);
        var error = Assert.ThrowsAny<Exception>(() => factory.CreateClient());
        Assert.Contains("proc needs inv", error.ToString(), StringComparison.Ordinal);
    }
}
