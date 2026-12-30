using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Ledger.Infrastructure;

namespace Zen36.IntegrationTests;

/// <summary>
/// An import: goods received, some gone already, then freight, duty and inspection added. What is still here becomes dearer, the rest is a cost,
/// and the account the agent's bill is booked against is credited with all of it.
/// </summary>
[Trait("Category", "Integration")]
public sealed class LandedCostApiTests(PostgresApiFixture fixture) : IClassFixture<PostgresApiFixture>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private HttpClient Maker => As("maker");

    private HttpClient Checker => As("checker");

    private HttpClient As(string user)
    {
        var client = fixture.Factory.CreateClient();
        client.DefaultRequestHeaders.Add(HttpCurrentUser.DevUserHeader, user);
        return client;
    }

    private static async Task<JsonElement> Expect(HttpResponseMessage response, HttpStatusCode status)
    {
        var text = await response.Content.ReadAsStringAsync(Ct);
        Assert.True(response.StatusCode == status, $"{(int)response.StatusCode} {response.StatusCode}: {text}");
        return text.Length == 0 ? default : JsonDocument.Parse(text).RootElement.Clone();
    }

    private async Task<JsonElement> Approve(string path, string by = "checker") =>
        await Expect(await As(by).PostAsJsonAsync($"/api/v1/{path}/approve", new { remarks = "ok" }, Ct), HttpStatusCode.OK);

    private async Task<JsonElement> Made(string path, object body) => await Expect(await Maker.PostAsJsonAsync($"/api/v1/{path}", body, Ct), HttpStatusCode.Created);

    private async Task<JsonElement> Refused(string path, object body, HttpStatusCode status, string code)
    {
        var problem = await Expect(await Maker.PostAsJsonAsync($"/api/v1/{path}", body, Ct), status);
        Assert.Equal(code, problem.GetProperty("code").GetString());
        return problem;
    }

    private async Task<(decimal Quantity, decimal Value)> Stock(string item)
    {
        var row = (await Expect(await Maker.GetAsync($"/api/v1/inv/balances?itemCode={item}&includeZero=true", Ct), HttpStatusCode.OK)).EnumerateArray().Single();
        return (row.GetProperty("quantity").GetDecimal(), row.GetProperty("value").GetDecimal());
    }

    [Fact]
    public async Task Freight_and_duty_make_the_goods_still_here_dearer()
    {
        foreach (var (code, type) in new[] { ("1200", "Asset"), ("2100", "Liability"), ("2150", "Liability"), ("5100", "Expense"), ("5900", "Expense") })
        {
            await Made("ledger/accounts", new { code, name = $"Account {code}", type });
        }

        await Made("ledger/currencies", new { code = "KES", name = "Kenya shilling", decimalPlaces = 2, isBase = true });
        await Made("ledger/ap/suppliers", new { code = "S1", name = "Shenzhen Electronics", currencyCode = "KES", payableAccountCode = "2100", paymentTermsDays = 30 });
        await Made("inv/warehouses", new { code = "MAIN", name = "Main store" });
        foreach (var (code, weight) in new[] { ("TV", 10m), ("CABLE", 0.5m) })
        {
            var item = await Made("inv/items", new { code, name = code, unit = "pcs", inventoryAccountCode = "1200", adjustmentAccountCode = "5900", weight });
            Assert.Equal(weight, item.GetProperty("weight").GetDecimal());
        }

        var order = await Made("proc/purchase-orders", new
        {
            supplierCode = "S1", orderDate = "2026-12-01", warehouseCode = "MAIN",
            lines = new[]
            {
                new { itemCode = "TV", description = "Television", quantity = 10m, unitPrice = 30_000m },
                new { itemCode = "CABLE", description = "Cable", quantity = 100m, unitPrice = 200m },
            },
        });
        await Approve($"proc/purchase-orders/{order.GetProperty("id")}");
        var receipt = await Made("proc/goods-receipts", new
        {
            orderId = order.GetProperty("id").GetGuid(), date = "2026-12-05", lines = new[] { new { lineNo = 1, quantity = 10m }, new { lineNo = 2, quantity = 100m } },
        });
        var receiptId = receipt.GetProperty("id").GetGuid();
        object Costs(string date, params object[] costs) => new { receiptIds = new[] { receiptId }, date, reference = "BL-778", costs };
        var costs = new object[]
        {
            new { description = "Sea freight", amount = 21_000m, basis = "Weight" },
            new { description = "Import duty", amount = 32_000m, basis = "Value" },
            new { description = "Inspection of the sets", amount = 1_000m, basis = "Quantity", itemCode = "TV" },
        };
        await Refused("proc/landed-costs", Costs("2026-12-10", costs), HttpStatusCode.UnprocessableEntity, "proc.nothing_in_stock_of"); // not received yet
        await Approve($"proc/goods-receipts/{receiptId}");

        // Four sets are gone before the agent sends the bill; stock moved after the date of the costs.
        var issue = await Made("inv/stock-documents", new
        {
            kind = "Issue", date = "2026-12-12", warehouseCode = "MAIN", contraAccountCode = "5100", lines = new[] { new { itemCode = "TV", quantity = 4m } },
        });
        await Approve($"inv/stock-documents/{issue.GetProperty("id")}");
        await Refused("inv/stock-documents", new
        {
            kind = "CostChange", date = "2026-12-12", warehouseCode = "MAIN", contraAccountCode = "2150", lines = new[] { new { itemCode = "TV", quantity = 4m } },
        }, HttpStatusCode.BadRequest, "inv.cost_change_invalid");
        await Refused("proc/landed-costs", Costs("2026-12-04", costs), HttpStatusCode.BadRequest, "proc.landed_cost_too_early");

        var preview = await Expect(await Maker.PostAsJsonAsync("/api/v1/proc/landed-costs/preview", Costs("2026-12-10", costs), Ct), HttpStatusCode.OK);
        var landed = await Made("proc/landed-costs", Costs("2026-12-10", costs));
        Assert.Equal(["CABLE 9000 200 290", "TV 45000 30000 34500"], Shares(preview));
        Assert.Equal(Shares(preview), Shares(landed.GetProperty("items")));
        Assert.Equal("LC-000001", landed.GetProperty("number").GetString());
        Assert.Equal((6m, 180_000m), await Stock("TV")); // waits for approval

        var path = $"proc/landed-costs/{landed.GetProperty("id")}";
        await Expect(await Maker.PostAsJsonAsync($"/api/v1/{path}/approve", new { }, Ct), HttpStatusCode.UnprocessableEntity);
        var done = await Approve(path);
        Assert.Equal(JsonValueKind.Null, done.GetProperty("postingError").ValueKind);
        Assert.Equal(54_000m, done.GetProperty("total").GetDecimal());
        Assert.Equal(36_000m, done.GetProperty("inStock").GetDecimal());
        Assert.Equal((6m, 207_000m), await Stock("TV"));
        Assert.Equal((100m, 29_000m), await Stock("CABLE"));
        Assert.Equal(["1200 36000 0", "2150 0 54000", "5900 18000 0"], await JournalAsync(done.GetProperty("stockDocumentNumber").GetString()!));
        await Expect(await Checker.PostAsync($"/api/v1/{path}/post", null, Ct), HttpStatusCode.Conflict);

        // The stock card shows it as value without quantity.
        var card = await Expect(await Maker.GetAsync("/api/v1/inv/items/TV/moves", Ct), HttpStatusCode.OK);
        var added = Assert.Single(card.EnumerateArray(), m => m.GetProperty("kind").GetString() == "CostChange");
        Assert.Equal((0m, 27_000m), (added.GetProperty("quantity").GetDecimal(), added.GetProperty("value").GetDecimal()));

        // The rest leaves at the new cost, to the last cent.
        var rest = await Made("inv/stock-documents", new
        {
            kind = "Issue", date = "2026-12-20", warehouseCode = "MAIN", contraAccountCode = "5100", lines = new[] { new { itemCode = "TV", quantity = 6m } },
        });
        Assert.Equal(207_000m, (await Approve($"inv/stock-documents/{rest.GetProperty("id")}")).GetProperty("totalValue").GetDecimal());
    }

    private static List<string> Shares(JsonElement items) => items.EnumerateArray().Select(i =>
        FormattableString.Invariant($"{i.GetProperty("itemCode")} {i.GetProperty("share").GetDecimal():0.##} {i.GetProperty("unitCost").GetDecimal():0.##} {i.GetProperty("landedUnitCost").GetDecimal():0.##}")).ToList();

    private async Task<List<string>> JournalAsync(string reference)
    {
        using var scope = fixture.Factory.Services.CreateScope();
        await using var conn = new NpgsqlConnection(scope.ServiceProvider.GetRequiredService<LedgerDbContext>().Database.GetConnectionString());
        await conn.OpenAsync(Ct);
        await using var cmd = new NpgsqlCommand(
            "SELECT l.account_code, l.debit, l.credit FROM ledger.journal_lines l JOIN ledger.journal_entries j ON j.id = l.journal_entry_id WHERE j.reference = $1 ORDER BY 1", conn);
        cmd.Parameters.AddWithValue(reference);
        var rows = new List<string>();
        await using var reader = await cmd.ExecuteReaderAsync(Ct);
        while (await reader.ReadAsync(Ct))
        {
            rows.Add(FormattableString.Invariant($"{reader.GetString(0)} {reader.GetDecimal(1):0.##} {reader.GetDecimal(2):0.##}"));
        }

        return rows;
    }
}
