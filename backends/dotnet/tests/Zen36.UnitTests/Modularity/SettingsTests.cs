using System.Reflection;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;
using Zen36.Infrastructure.Common.Modularity;
using Zen36.Modules.Crm;
using Zen36.Modules.Identity;
using Zen36.Modules.Inventory.Domain;
using Zen36.SharedKernel.Settings;

namespace Zen36.UnitTests.Modularity;

/// <summary>What the settings screen may change: declared once per module, named in the screen's words, and applied live.</summary>
public sealed class SettingsTests
{
    private static readonly IReadOnlyList<IModule> Modules =
    [
        .. typeof(SettingsTests).Assembly.GetReferencedAssemblies().Append(typeof(IdentityModule).Assembly.GetName()).DistinctBy(a => a.Name)
            .Where(a => a.Name!.StartsWith("Zen36.Modules.", StringComparison.Ordinal)).Select(Assembly.Load)
            .SelectMany(a => a.GetExportedTypes()).Where(t => t is { IsClass: true, IsAbstract: false } && typeof(IModule).IsAssignableFrom(t))
            .Select(t => (IModule)Activator.CreateInstance(t)!),
    ];

    private static readonly IReadOnlyList<SettingDefinition> All = [.. Modules.SelectMany(m => m.Settings)];

    private static DirectoryInfo Root()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(dir!.FullName, "modules", "core.json")))
        {
            dir = dir.Parent;
        }

        return dir;
    }

    [Fact]
    public void Each_setting_is_declared_once_and_has_its_words()
    {
        Assert.True(Modules.Count >= 16, $"only {Modules.Count} modules seen");
        Assert.Equal(All.Count, All.Select(s => s.Key).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        using var words = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root().FullName, "frontend", "src", "lib", "i18n", "en.json")));
        Assert.Equal([], All.Where(s => !words.RootElement.TryGetProperty("settings.item." + s.Key, out _)).Select(s => s.Key));
    }

    /// <summary>A mistyped key would show a setting that changes nothing.</summary>
    [Fact]
    public void Each_setting_is_a_property_of_its_options()
    {
        var options = Modules.SelectMany(m => m.GetType().Assembly.GetExportedTypes()).Where(t => t.GetField("SectionName") is not null)
            .ToDictionary(t => (string)t.GetField("SectionName")!.GetValue(null)!);
        var wrong = All.Where(s => !s.Key.StartsWith("Approvals:", StringComparison.Ordinal))
            .Where(s => s.Key.Split(':') is not [var section, .. { Length: > 0 } names]
                || names.Aggregate(options.GetValueOrDefault(section), (type, name) => type?.GetProperty(name)?.PropertyType) is null);
        Assert.Equal([], wrong.Select(s => s.Key));
    }

    [Fact]
    public void Each_record_with_approval_can_be_set()
    {
        var types = Modules.SelectMany(m => m.GetType().Assembly.GetExportedTypes())
            .Select(t => t.GetField("RecordType", BindingFlags.Public | BindingFlags.Static)?.GetValue(null) as string).OfType<string>()
            .Concat(Enum.GetValues<StockDocumentKind>().Where(k => k != StockDocumentKind.CostChange).Select(StockDocument.RecordTypeOf));
        Assert.Equal(types.Select(t => Setting.Approval(t).Key).Order(StringComparer.Ordinal), All.Select(s => s.Key).Where(k => k.StartsWith("Approvals:", StringComparison.Ordinal)).Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("Iam:BootstrapToken")]
    [InlineData("Iam:PasswordHashIterations")]
    [InlineData("ConnectionStrings:Zen36")]
    [InlineData("Edms:StoragePath")]
    [InlineData("Hr:StoragePath")]
    [InlineData("Tax:Etims:Mode")]
    [InlineData("Banking:Gateway:Mode")]
    [InlineData("Education:CustomerPrefix")] // existing students' accounts carry it
    public void Secrets_and_technical_settings_stay_in_the_file(string key) => Assert.DoesNotContain(All, s => s.Key == key);

    [Fact]
    public void A_change_reaches_options_at_once_and_going_back_gives_the_files_value()
    {
        var overrides = new SettingOverrides();
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Crm:LowResolveHours"] = "72" }).Add(overrides).Build();
        using var services = new ServiceCollection().ConfigureLive<CrmOptions>(config.GetSection("Crm")).BuildServiceProvider();
        int Hours() => services.GetRequiredService<IOptions<CrmOptions>>().Value.LowResolveHours;

        Assert.Equal(72, Hours());
        overrides.Replace(new Dictionary<string, string> { ["Crm:LowResolveHours"] = "48" });
        Assert.Equal(48, Hours());
        Assert.Equal(48, services.GetRequiredService<IOptionsMonitor<CrmOptions>>().CurrentValue.LowResolveHours);
        Assert.Equal("72", overrides.FileValue(config, "Crm:LowResolveHours"));
        overrides.Replace(new Dictionary<string, string>());
        Assert.Equal(72, Hours());
    }
}
