using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;
using Zen36.SharedKernel;
using Zen36.Infrastructure.Common.Modularity;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Identity.Application.Services;
using Zen36.Modules.Ledger.Infrastructure;
using Zen36.SharedKernel.Settings;

namespace Zen36.IntegrationTests;

/// <summary>Settings changed through the API: checked, approved by a second person, applied without a restart, kept as history.</summary>
[Trait("Category", "Integration")]
public sealed class SettingsApiTests(PostgresApiFixture fixture) : IClassFixture<PostgresApiFixture>
{
    private const string Hours = "Crm:LowResolveHours";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<JsonElement> Send(string user, HttpMethod method, string path, object? body, HttpStatusCode expected)
    {
        using var client = fixture.Factory.CreateClient();
        client.DefaultRequestHeaders.Add(HttpCurrentUser.DevUserHeader, user);
        using var request = new HttpRequestMessage(method, "/api/v1/" + path) { Content = body is null ? null : JsonContent.Create(body) };
        var response = await client.SendAsync(request, Ct);
        var text = await response.Content.ReadAsStringAsync(Ct);
        Assert.True(response.StatusCode == expected, $"{user} {method} {path}: {(int)response.StatusCode} {text}");
        return JsonDocument.Parse(text).RootElement.Clone();
    }

    private Task<JsonElement> Change(string user, HttpStatusCode expected, params (string Key, string? Value)[] changes) =>
        Send(user, HttpMethod.Put, "iam/settings", new { changes = changes.Select(c => new { key = c.Key, value = c.Value }) }, expected);

    private async Task<JsonElement> Setting(string key) =>
        (await Send("alice", HttpMethod.Get, "iam/settings", null, HttpStatusCode.OK)).GetProperty("settings").EnumerateArray().Single(s => s.GetProperty("key").GetString() == key);

    private static string? Text(JsonElement e, string name) => e.GetProperty(name).GetString();

    private async Task Approve(string user, string key)
    {
        var waiting = (await Setting(key)).GetProperty("waiting");
        await Send(user, HttpMethod.Post, $"iam/settings/changes/{waiting.GetProperty("id").GetGuid()}/approve", new { remarks = "ok" }, HttpStatusCode.OK);
    }

    private async Task<int> HoursForLowTicket(string subject)
    {
        var ticket = await Send("alice", HttpMethod.Post, "crm/tickets", new { subject, priority = "Low" }, HttpStatusCode.Created);
        return (int)Math.Round((ticket.GetProperty("dueAt").GetDateTimeOffset() - ticket.GetProperty("openedAt").GetDateTimeOffset()).TotalHours);
    }

    /// <summary>Kampala has the same time as Nairobi, so the other tests do not notice.</summary>
    [Fact]
    public async Task The_company_time_zone_is_a_setting_and_applies_at_once()
    {
        const string zone = "Company:TimeZone";
        Assert.Equal(("Africa/Nairobi", "Choice"), (Text(await Setting(zone), "value"), Text(await Setting(zone), "kind")));
        await Change("alice", HttpStatusCode.BadRequest, (zone, "Africa/Atlantis"));
        await Change("alice", HttpStatusCode.OK, (zone, "Africa/Kampala"));
        await Approve("bob", zone);
        Assert.Equal("Africa/Kampala", BusinessTime.Name);
        await Change("alice", HttpStatusCode.OK, (zone, null));
        await Approve("bob", zone);
        Assert.Equal("Africa/Nairobi", BusinessTime.Name);
    }

    [Fact]
    public async Task A_change_waits_for_a_second_person_then_applies_at_once_and_stays_in_the_history()
    {
        Assert.Equal(72, await HoursForLowTicket("Printer is out of toner"));
        var before = await Setting(Hours);
        Assert.Equal(("72", "72", "crm", false), (Text(before, "value"), Text(before, "fileValue"), Text(before, "module"), before.GetProperty("isChanged").GetBoolean()));

        await Change("alice", HttpStatusCode.OK, (Hours, "48"));
        var waiting = await Setting(Hours);
        Assert.Equal(("72", "48", "alice"), (Text(waiting, "value"), Text(waiting.GetProperty("waiting"), "newValue"), Text(waiting.GetProperty("waiting"), "maker")));
        Assert.Equal(72, await HoursForLowTicket("Mouse does not work"));

        // Bob changes the figure: he is the maker now, so Alice approves.
        await Change("bob", HttpStatusCode.OK, (Hours, "36"));
        var id = (await Setting(Hours)).GetProperty("waiting").GetProperty("id").GetGuid();
        Assert.Equal("audit.maker_cannot_check", Text(await Send("bob", HttpMethod.Post, $"iam/settings/changes/{id}/approve", null, HttpStatusCode.UnprocessableEntity), "code"));
        await Approve("alice", Hours);
        Assert.Equal(36, await HoursForLowTicket("Screen flickers"));

        // A copy of the API that starts now reads it from the database.
        fixture.Factory.Services.GetRequiredService<SettingOverrides>().Replace(new Dictionary<string, string>());
        Assert.Equal(72, await HoursForLowTicket("Before the settings are read again"));
        await fixture.Factory.Services.GetRequiredService<SettingsLoader>().LoadAsync(Ct);
        Assert.Equal(36, await HoursForLowTicket("After"));

        // Rejected and taken back changes leave things as they are.
        await Change("alice", HttpStatusCode.OK, (Hours, "1"));
        id = (await Setting(Hours)).GetProperty("waiting").GetProperty("id").GetGuid();
        await Send("bob", HttpMethod.Post, $"iam/settings/changes/{id}/reject", new { remarks = "too short" }, HttpStatusCode.OK);
        await Change("alice", HttpStatusCode.OK, (Hours, "2"));
        await Change("alice", HttpStatusCode.OK, (Hours, "36"));
        Assert.Equal(JsonValueKind.Null, (await Setting(Hours)).GetProperty("waiting").ValueKind);

        // Back to the file's value.
        await Change("alice", HttpStatusCode.OK, (Hours, null));
        await Approve("bob", Hours);
        var after = await Setting(Hours);
        Assert.Equal(("72", false), (Text(after, "value"), after.GetProperty("isChanged").GetBoolean()));
        Assert.Equal(72, await HoursForLowTicket("Back to standard"));

        var history = (await Send("alice", HttpMethod.Get, "iam/settings/changes?key=" + Hours, null, HttpStatusCode.OK)).EnumerateArray().ToList();
        Assert.Equal([("36", null, "Approved"), ("36", "1", "Rejected"), ("72", "36", "Approved")], history.Select(h => (Text(h, "oldValue"), Text(h, "newValue"), Text(h, "status"))));

        using var scope = fixture.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LedgerDbContext>().Database;
        await Assert.ThrowsAsync<PostgresException>(() => db.ExecuteSqlRawAsync("UPDATE iam.setting_changes SET new_value = '5'", Ct));
        await Assert.ThrowsAsync<PostgresException>(() => db.ExecuteSqlRawAsync("DELETE FROM iam.setting_changes", Ct));
    }

    [Fact]
    public async Task Wrong_values_are_refused_and_accounts_must_fit()
    {
        await Send("alice", HttpMethod.Post, "ledger/accounts", new { code = "1200", name = "Stock", type = "Asset" }, HttpStatusCode.Created);
        await Send("alice", HttpMethod.Post, "ledger/accounts", new { code = "5150", name = "Medicines used", type = "Expense" }, HttpStatusCode.Created);
        foreach (var (key, value, code) in new[]
        {
            ("Iam:BootstrapToken", "x", "iam.setting_unknown"), ("Iam:PasswordMinLength", "6", "iam.setting_invalid"), ("Iam:PasswordMinLength", "ten", "iam.setting_invalid"),
            ("Iam:PasswordRequireDigit", "maybe", "iam.setting_invalid"), ("Education:RankBy", "Luck", "iam.setting_invalid"), ("Healthcare:DrugCostAccountCode", "9999", "iam.setting_invalid"),
            ("Healthcare:DrugCostAccountCode", "1200", "iam.setting_invalid"), ("Healthcare:DrugCostAccountCode", "", "iam.setting_invalid"),
            ("Healthcare:PharmacyWarehouseCode", "NONE", "iam.setting_invalid"),
        })
        {
            Assert.Equal(code, Text(await Change("alice", HttpStatusCode.BadRequest, ("Tax:Pin", "P051234567A"), (key, value)), "code"));
        }

        Assert.Equal(JsonValueKind.Null, (await Setting("Tax:Pin")).GetProperty("waiting").ValueKind); // all or none
        await Change("alice", HttpStatusCode.BadRequest);
        await Send("alice", HttpMethod.Post, "inv/warehouses", new { code = "SHOP", name = "Shop floor" }, HttpStatusCode.Created);
        await Change("alice", HttpStatusCode.OK, ("Healthcare:DrugCostAccountCode", "5150"), ("Education:RankBy", "total"), ("Healthcare:PharmacyWarehouseCode", "shop"));
        Assert.Equal("SHOP", Text((await Setting("Healthcare:PharmacyWarehouseCode")).GetProperty("waiting"), "newValue"));
        Assert.Equal("Total", Text((await Setting("Education:RankBy")).GetProperty("waiting"), "newValue"));

        // The account is closed before the change is approved.
        using (var scope = fixture.Factory.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<LedgerDbContext>().Database.ExecuteSqlRawAsync("UPDATE ledger.accounts SET is_active = false WHERE code = '5150'", Ct);
        }

        var id = (await Setting("Healthcare:DrugCostAccountCode")).GetProperty("waiting").GetProperty("id").GetGuid();
        await Send("bob", HttpMethod.Post, $"iam/settings/changes/{id}/approve", null, HttpStatusCode.BadRequest);
    }

    /// <summary>A kind without a list would leave its settings impossible to set.</summary>
    [Fact]
    public void Each_coded_kind_has_its_list()
    {
        using var scope = fixture.Factory.Services.CreateScope();
        Assert.Equal([SettingKind.Account, SettingKind.Currency, SettingKind.Warehouse], scope.ServiceProvider.GetServices<ISettingChoices>().Select(c => c.Kind).Order());
    }

    [Fact]
    public async Task Approval_of_a_record_can_be_switched_off_by_two_people()
    {
        const string key = "Approvals:Modules:fin:Records:tax_code";
        Assert.Equal("true", Text(await Setting(key), "value")); // from the module's own switch in the file
        await Change("alice", HttpStatusCode.OK, (key, "false"));
        await Approve("bob", key);
        await Send("alice", HttpMethod.Post, "ledger/accounts", new { code = "2200", name = "VAT", type = "Liability" }, HttpStatusCode.Created);
        var tax = await Send("alice", HttpMethod.Post, "ledger/tax-codes", new { code = "V16", name = "VAT 16%", rate = 16, outputAccountCode = "2200", inputAccountCode = "2200" }, HttpStatusCode.Created);
        Assert.Equal("Approved", Text(tax, "status"));
    }
}
