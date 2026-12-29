using System.Text.Json;
using Xunit;
using Zen36.Modules.Clients.Domain;

namespace Zen36.UnitTests.Clients;

public sealed class ClientsTests
{
    private static readonly SoldModule[] Sold = [new("fin", "Finance", []), new("inv", "Inventory", ["fin"]), new("proc", "Procurement", ["fin", "inv"]), new("edu", "Education", ["fin"])];

    private static readonly ClientSetup Full = new()
    {
        LegalName = "Mwanga Academy Ltd", TaxPin = "P051234567X", Country = "KE", ContactName = "Head teacher", ContactPhone = "0700000000", Stack = ClientStack.DotNet, Hosting = ClientHosting.Ours,
        WebAddress = "https://erp.mwanga.example", Modules = ["edu", "fin"], Currency = "KES", TimeZone = "Africa/Nairobi", YearStartMonth = 1, NoApprovalIn = ["edu"], IdleTimeoutMinutes = 20,
        MailHost = "smtp.example.com", MailFrom = "erp@mwanga.example", OldSystem = OldSystem.Excel,
    };

    [Fact]
    public void Half_filled_in_is_fine_but_wrong_is_not()
    {
        Assert.True(SetupRules.Check(new(), Sold).IsSuccess);
        var tidy = SetupRules.Check(new() { LegalName = "  Mwanga ", TaxPin = " ", Currency = "kes", Modules = ["FIN", "fin"] }, Sold).Value;
        Assert.Equal(("Mwanga", null, "KES"), (tidy.LegalName, tidy.TaxPin, tidy.Currency));
        Assert.Equal(["fin"], tidy.Modules);
        ClientSetup[] wrong =
        [
            new() { Modules = ["finn"] }, new() { NoApprovalIn = ["x"] }, new() { Country = "KEN" }, new() { Currency = "K1S" }, new() { TimeZone = "Mars/Base" }, new() { YearStartMonth = 13 }, new() { PasswordMinLength = 4 },
            new() { IdleTimeoutMinutes = 0 }, new() { ContactEmail = "nobody" }, new() { MailFrom = "ERP <a@b.c>" }, new() { WebAddress = "http://erp.example" }, new() { LegalName = new('x', 201) },
        ];
        Assert.All(wrong, w => Assert.True(SetupRules.Check(w, Sold).IsFailure, w.ToString()));
    }

    [Fact]
    public void Says_what_is_missing_and_which_module_lacks_another()
    {
        Assert.Empty(SetupRules.Missing(Full, Sold));
        Assert.Equal(["legalName", "needs:proc:fin", "needs:proc:inv"], SetupRules.Missing(Full with { LegalName = null, Modules = ["proc"] }, Sold));
        Assert.Contains("stack", SetupRules.Missing(new(), Sold));
    }

    [Fact]
    public void The_file_has_the_names_of_the_stack()
    {
        var net = SettingsFile.For(Full);
        Assert.Equal("appsettings.Production.local.json", net.Name);
        var json = JsonDocument.Parse(net.Content).RootElement;
        Assert.Equal("Africa/Nairobi", json.GetProperty("Company").GetProperty("TimeZone").GetString());
        Assert.Equal("KES", json.GetProperty("Education").GetProperty("CurrencyCode").GetString());
        Assert.False(json.GetProperty("Approvals").GetProperty("Modules").GetProperty("edu").GetProperty("Required").GetBoolean());
        Assert.True(json.GetProperty("Approvals").GetProperty("Modules").GetProperty("fin").GetProperty("Required").GetBoolean());
        Assert.False(json.TryGetProperty("Tax", out _)); // not bought

        var java = SettingsFile.For(Full with { Stack = ClientStack.Java });
        Assert.Equal("application-local.yml", java.Name);
        var zen = JsonDocument.Parse(java.Content).RootElement.GetProperty("zen36");
        Assert.Equal(["edu", "fin"], zen.GetProperty("licensing").GetProperty("enabled-modules").EnumerateArray().Select(m => m.GetString()));
        Assert.Equal(20, zen.GetProperty("iam").GetProperty("idle-timeout-minutes").GetInt32());

        Assert.False(zen.GetProperty("mail").TryGetProperty("host", out _)); // Java does not send mail yet
        Assert.Contains("mailNotSent", java.ToDo);
        Assert.DoesNotContain("mailPassword", java.ToDo);

        Assert.Contains("moveData", net.ToDo);
        Assert.Contains("mailPassword", net.ToDo);
        Assert.DoesNotContain("moveData", SettingsFile.For(Full with { OldSystem = OldSystem.Nothing }).ToDo);
    }
}
