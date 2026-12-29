using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;
using Zen36.Infrastructure.Common.Security;

namespace Zen36.IntegrationTests;

/// <summary>Lists from an old system over HTTP: check only, all or nothing, rows that lean on rows above them, and a full-size file.</summary>
[Trait("Category", "Integration")]
public sealed class RowImportApiTests(PostgresApiFixture fixture) : IClassFixture<PostgresApiFixture>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<JsonElement> Send(HttpMethod method, string path, object? body = null, HttpStatusCode expected = HttpStatusCode.OK)
    {
        using var client = fixture.Factory.CreateClient();
        client.DefaultRequestHeaders.Add(HttpCurrentUser.DevUserHeader, "alice");
        using var request = new HttpRequestMessage(method, $"/api/v1/{path}") { Content = body is null ? null : JsonContent.Create(body) };
        var response = await client.SendAsync(request, Ct);
        var text = await response.Content.ReadAsStringAsync(Ct);
        Assert.True(response.StatusCode == expected, $"{method} {path}: {(int)response.StatusCode} {text}");
        return JsonDocument.Parse(text).RootElement.Clone();
    }

    private Task<JsonElement> Import(string list, bool checkOnly, params object[] rows) => Send(HttpMethod.Post, $"{list}/import", new { checkOnly, rows });

    private async Task<int> Count(string list) => (await Send(HttpMethod.Get, list == "edu/students" ? $"{list}?year={DateTime.UtcNow.Year}" : list)).GetArrayLength();

    private static List<string> Problems(JsonElement result) =>
        [.. result.GetProperty("problems").EnumerateArray().Select(p => $"{p.GetProperty("row").GetInt32()} {p.GetProperty("code").GetString()}")];

    /// <summary>Check leaves nothing behind; then the same rows are saved; then every one of them is there already.</summary>
    private async Task CheckedThenSaved(string list, string takenCode, params object[] rows)
    {
        var before = await Count(list);
        var check = await Import(list, true, rows);
        Assert.Empty(Problems(check));
        Assert.False(check.GetProperty("saved").GetBoolean());
        Assert.Equal(before, await Count(list));

        Assert.True((await Import(list, false, rows)).GetProperty("saved").GetBoolean());
        Assert.Equal(before + rows.Length, await Count(list));
        Assert.Equal(Enumerable.Range(1, rows.Length).Select(i => $"{i} {takenCode}"), Problems(await Import(list, false, rows)));
    }

    [Fact]
    public async Task Six_lists_come_in_checked_and_whole()
    {
        await CheckedThenSaved("ledger/accounts", "ledger.account_code_taken",
            new { code = "1100", name = "Trade receivables", type = "Asset" }, new { code = "1200", name = "Stock", type = "Asset" },
            new { code = "2100", name = "Trade payables", type = "Liability" }, new { code = "5100", name = "Stock differences", type = "Expense" });

        // One good row among bad ones is not saved either, and the same code twice in a file is found.
        var mixed = await Import("ledger/accounts", false, new { code = "1300", name = "Prepaid", type = "Asset" }, new { code = "", name = "No code", type = "Asset" },
            new { code = "1300", name = "Prepaid again", type = "Asset" });
        Assert.Equal(["2 request.invalid", "3 ledger.account_code_taken"], Problems(mixed));
        Assert.False(mixed.GetProperty("saved").GetBoolean());
        Assert.DoesNotContain("1300", (await Send(HttpMethod.Get, "ledger/accounts")).EnumerateArray().Select(a => a.GetProperty("code").GetString()));

        await Send(HttpMethod.Post, "ledger/currencies", new { code = "KES", name = "Kenya shilling", decimalPlaces = 2, isBase = true }, HttpStatusCode.Created);
        await CheckedThenSaved("ledger/ar/customers", "ledger.customer_code_taken",
            new { code = "C001", name = "Baraka Stores", currencyCode = "KES", receivableAccountCode = "1100", paymentTermsDays = 30, creditLimit = 50000 },
            new { code = "C002", name = "Imani Traders", currencyCode = "KES", receivableAccountCode = "1100", paymentTermsDays = 0 });
        Assert.Equal(["1 ledger.account_not_found"], Problems(await Import("ledger/ar/customers", true,
            new { code = "C003", name = "Lost", currencyCode = "KES", receivableAccountCode = "9999", paymentTermsDays = 0 })));
        await CheckedThenSaved("ledger/ap/suppliers", "ledger.supplier_code_taken",
            new { code = "S001", name = "Rift Millers", currencyCode = "KES", payableAccountCode = "2100", paymentTermsDays = 14 });
        await CheckedThenSaved("inv/items", "inv.item_exists",
            new { code = "MAIZE-2KG", name = "Maize flour 2 kg", unit = "bag", inventoryAccountCode = "1200", adjustmentAccountCode = "5100", reorderLevel = 20 });
        await CheckedThenSaved("hr/employees", "hr.employee_exists",
            new { code = "E001", name = "Wanjiru Kamau", department = "Stores", hireDate = "2020-02-01", basicSalary = 45000 });

        await Send(HttpMethod.Post, "edu/grades", new { code = "G7", name = "Grade 7", level = 7 }, HttpStatusCode.Created);
        await Send(HttpMethod.Post, "edu/streams", new { code = "7E", gradeCode = "G7", name = "7 East" }, HttpStatusCode.Created);
        var year = DateTime.UtcNow.Year;
        await CheckedThenSaved("edu/students", "edu.exists",
            new { admissionNo = "A001", streamCode = "7E", year, admittedOn = $"{year}-01-10", firstName = "Amani", lastName = "Otieno", guardianPhone = "0700000001" });
    }

    [Fact]
    public async Task A_full_file_is_one_request_and_a_longer_one_is_refused()
    {
        object Row(int i) => new { code = $"BIG{i:0000}", name = $"Employee {i}", hireDate = "2021-01-01", basicSalary = 30000 };
        var watch = System.Diagnostics.Stopwatch.StartNew();
        Assert.True((await Import("hr/employees", false, [.. Enumerable.Range(1, 2000).Select(Row)])).GetProperty("saved").GetBoolean());
        TestContext.Current.TestOutputHelper?.WriteLine($"2000 rows in {watch.Elapsed.TotalSeconds:0.0} s");
        Assert.InRange(watch.Elapsed.TotalSeconds, 0, 60);
        await Send(HttpMethod.Post, "hr/employees/import", new { checkOnly = true, rows = Enumerable.Range(1, 2001).Select(Row) }, HttpStatusCode.BadRequest);
        await Send(HttpMethod.Post, "hr/employees/import", new { checkOnly = true, rows = Array.Empty<object>() }, HttpStatusCode.BadRequest);
    }
}
