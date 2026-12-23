using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using Zen36.Infrastructure.Common.Modularity;

namespace Zen36.UnitTests.Modularity;

/// <summary>Per-client setup: which modules (licence), in which order, and which menu entries.</summary>
public sealed class ClientMenuTests
{
    private const string Product = """{ "Licensing": { "EnabledModules": [ "fin", "inv", "proc", "hr" ] } }""";

    private static readonly IReadOnlyList<IModule> All = [new Fake("core", true), new Fake("fin"), new Fake("inv"), new Fake("proc"), new Fake("hr")];

    private static IConfigurationRoot Config(params string[] files) =>
        files.Aggregate(new ConfigurationBuilder(), (b, json) => (ConfigurationBuilder)b.AddJsonStream(new MemoryStream(Encoding.UTF8.GetBytes(json)))).Build();

    private static string Licensed(params string[] files) => string.Join(",", ModuleHostExtensions.LicensedModules(Config(files), All).Select(m => m.Code));

    private static ClientMenu Menu(params string[] files)
    {
        var config = Config(files);
        return ClientMenu.Read(config, ModuleHostExtensions.LicensedModules(config, All), All.Select(m => m.Code));
    }

    [Theory]
    [InlineData("""{ "Licensing": { "EnabledModules": [ "hr" ] } }""", "core,hr")] // not core,fin,inv,proc,hr as list merging gives
    [InlineData("""{ "Licensing": { "EnabledModules": [ ] } }""", "core")]
    [InlineData("{ }", "core,fin,inv,proc,hr")]
    public void A_clients_licence_list_replaces_the_default(string client, string expected) => Assert.Equal(expected, Licensed(Product, client));

    [Fact]
    public void Environment_style_settings_replace_the_whole_list_too()
    {
        var config = new ConfigurationBuilder().AddJsonStream(new MemoryStream(Encoding.UTF8.GetBytes(Product)))
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Licensing:EnabledModules:0"] = "PROC" }).Build();
        Assert.Equal(["core", "proc"], ModuleHostExtensions.LicensedModules(config, All).Select(m => m.Code));
    }

    [Fact]
    public void Order_puts_listed_modules_first_and_core_last() =>
        Assert.Equal(["proc", "hr", "fin", "inv", "core"], Menu(Product, """{ "Menu": { "Order": [ "proc", "hr" ] } }""").Modules.Select(m => m.Module.Code));

    [Fact]
    public void Core_can_be_placed_and_an_unlicensed_module_in_the_order_stays_out() =>
        Assert.Equal(["core", "hr"], Menu("""{ "Licensing": { "EnabledModules": [ "hr" ] }, "Menu": { "Order": [ "fin", "core" ] } }""").Modules.Select(m => m.Module.Code));

    [Fact]
    public void Screens_are_kept_per_module_in_order_and_null_means_all()
    {
        var menu = Menu(Product, """{ "Menu": { "Screens": { "fin": [ "/ledger/journals/new", "/ledger/accounts" ] } } }""");
        Assert.Equal(["/ledger/journals/new", "/ledger/accounts"], menu.Modules.Single(m => m.Module.Code == "fin").Screens);
        Assert.Null(menu.Modules.Single(m => m.Module.Code == "hr").Screens);
    }

    [Theory]
    [InlineData("""{ "Licensing": { "EnabledModules": [ "finn" ] } }""")]
    [InlineData("""{ "Menu": { "Order": [ "finn" ] } }""")]
    [InlineData("""{ "Menu": { "Screens": { "finn": [ "/x" ] } } }""")]
    public void A_mistyped_module_stops_the_start(string client) =>
        Assert.Contains("finn", Assert.Throws<InvalidOperationException>(() => Menu(Product, client)).Message, StringComparison.Ordinal);

    private sealed class Fake(string code, bool alwaysOn = false) : IModule
    {
        public string Code => code;

        public string Name => code;

        public bool AlwaysOn => alwaysOn;

        public IReadOnlyList<string> Permissions => [];

        public void Register(IServiceCollection services, IConfiguration configuration)
        {
        }

        public Task MigrateAsync(IServiceProvider services, CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
