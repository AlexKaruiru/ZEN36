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
/// Inventory and fixed assets through the API on PostgreSQL: stock receipts at cost, average-cost issues, transfers,
/// counts with shrinkage; asset capitalisation, schedule, depreciation run, transfer and disposal with gain or loss;
/// journals checked in SQL and the guards that keep posted records as they are.
/// </summary>
[Trait("Category", "Integration")]
public sealed class InventoryFixedAssetsApiTests(PostgresApiFixture fixture) : IClassFixture<PostgresApiFixture>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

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

    private async Task<JsonElement> Approve(string path) =>
        await Expect(await Checker.PostAsJsonAsync($"/api/v1/{path}/approve", new { remarks = "ok" }, Ct), HttpStatusCode.OK);

    private async Task SetUpAsync()
    {
        var m = Maker;
        var accounts = await Expect(await m.GetAsync("/api/v1/ledger/accounts", Ct), HttpStatusCode.OK);
        if (accounts.EnumerateArray().Any(a => a.GetProperty("code").GetString() == "1500"))
        {
            return;
        }

        foreach (var (code, type) in new[] { ("1010", "Asset"), ("1200", "Asset"), ("1500", "Asset"), ("1590", "Asset"), ("2100", "Liability"), ("3000", "Equity"),
                     ("5300", "Expense"), ("5900", "Expense"), ("6500", "Expense"), ("6590", "Expense") })
        {
            await Expect(await m.PostAsJsonAsync("/api/v1/ledger/accounts", new { code, name = $"Account {code}", type }, Ct), HttpStatusCode.Created);
        }

        await Expect(await m.PostAsJsonAsync("/api/v1/ledger/currencies", new { code = "KES", name = "Kenya shilling", decimalPlaces = 2, isBase = true }, Ct), HttpStatusCode.Created);
    }

    private async Task<List<(string Account, decimal Debit, decimal Credit)>> JournalLines(Guid journalId)
    {
        using var scope = fixture.Factory.Services.CreateScope();
        await using var conn = new NpgsqlConnection(scope.ServiceProvider.GetRequiredService<LedgerDbContext>().Database.GetConnectionString());
        await conn.OpenAsync(Ct);
        await using var cmd = new NpgsqlCommand(
            "SELECT account_code, SUM(debit), SUM(credit) FROM ledger.journal_lines WHERE journal_entry_id = @id GROUP BY account_code ORDER BY account_code", conn);
        cmd.Parameters.AddWithValue("id", journalId);
        var rows = new List<(string, decimal, decimal)>();
        await using var reader = await cmd.ExecuteReaderAsync(Ct);
        while (await reader.ReadAsync(Ct))
        {
            rows.Add((reader.GetString(0), reader.GetDecimal(1), reader.GetDecimal(2)));
        }

        return rows;
    }

    private async Task<bool> SqlRefused(string sql)
    {
        using var scope = fixture.Factory.Services.CreateScope();
        try
        {
            await scope.ServiceProvider.GetRequiredService<LedgerDbContext>().Database.ExecuteSqlRawAsync(sql, Ct);
            return false;
        }
        catch (PostgresException)
        {
            return true;
        }
    }

    private async Task<JsonElement> PostedStock(object document)
    {
        var created = await Expect(await Maker.PostAsJsonAsync("/api/v1/inv/stock-documents", document, Ct), HttpStatusCode.Created);
        var posted = await Approve($"inv/stock-documents/{created.GetProperty("id").GetGuid()}");
        Assert.True(posted.GetProperty("postedAt").ValueKind != JsonValueKind.Null, posted.GetRawText());
        return posted;
    }

    private async Task<(decimal Qty, decimal Value)> Stock(string warehouse)
    {
        var rows = await Expect(await Maker.GetAsync($"/api/v1/inv/balances?itemCode=INK&warehouseCode={warehouse}&includeZero=true", Ct), HttpStatusCode.OK);
        var row = rows.EnumerateArray().Single();
        return (row.GetProperty("quantity").GetDecimal(), row.GetProperty("value").GetDecimal());
    }

    [Fact]
    public async Task Stock_moves_at_average_cost_and_a_count_books_the_shortage()
    {
        await SetUpAsync();
        await Expect(await Maker.PostAsJsonAsync("/api/v1/inv/warehouses", new { code = "WH1", name = "Main store" }, Ct), HttpStatusCode.Created);
        await Expect(await Maker.PostAsJsonAsync("/api/v1/inv/warehouses", new { code = "WH2", name = "Branch store" }, Ct), HttpStatusCode.Created);
        await Expect(await Maker.PostAsJsonAsync("/api/v1/inv/items", new
        {
            code = "INK", name = "Printer ink", unit = "pc", inventoryAccountCode = "1200", adjustmentAccountCode = "5900", reorderLevel = (decimal?)120m,
        }, Ct), HttpStatusCode.Created);

        var opening = await PostedStock(new
        {
            kind = "Receipt", date = "2026-12-01", warehouseCode = "WH1", toWarehouseCode = (string?)null, contraAccountCode = (string?)"3000", reference = "OPEN", notes = (string?)null,
            lines = new[] { new { itemCode = "INK", quantity = 100m, unitCost = (decimal?)10m } },
        });
        Assert.Equal([("1200", 1_000m, 0m), ("3000", 0m, 1_000m)], await JournalLines(opening.GetProperty("journalId").GetGuid()));
        await PostedStock(new
        {
            kind = "Receipt", date = "2026-12-02", warehouseCode = "WH1", toWarehouseCode = (string?)null, contraAccountCode = (string?)"2100", reference = "LOT2", notes = (string?)null,
            lines = new[] { new { itemCode = "INK", quantity = 50m, unitCost = (decimal?)16m } },
        });
        Assert.Equal((150m, 1_800m), await Stock("WH1")); // average 12
        Assert.Equal("maker", opening.GetProperty("createdBy").GetString());
        var firstMove = (await Expect(await Maker.GetAsync("/api/v1/inv/items/INK/moves", Ct), HttpStatusCode.OK))[0];
        Assert.Equal(opening.GetProperty("id").GetGuid(), firstMove.GetProperty("documentId").GetGuid());

        var tooMuch = await Maker.PostAsJsonAsync("/api/v1/inv/stock-documents", new
        {
            kind = "Issue", date = "2026-12-03", warehouseCode = "WH1", toWarehouseCode = (string?)null, contraAccountCode = (string?)"5300", reference = (string?)null, notes = (string?)null,
            lines = new[] { new { itemCode = "INK", quantity = 151m, unitCost = (decimal?)null } },
        }, Ct);
        if (tooMuch.StatusCode == HttpStatusCode.Created)
        {
            var refused = await Checker.PostAsJsonAsync($"/api/v1/inv/stock-documents/{(await Expect(tooMuch, HttpStatusCode.Created)).GetProperty("id").GetGuid()}/approve", new { remarks = "ok" }, Ct);
            var body = await refused.Content.ReadAsStringAsync(Ct);
            Assert.True(refused.StatusCode != HttpStatusCode.OK || body.Contains("\"postedAt\":null", StringComparison.Ordinal), $"issuing more than on hand posted: {body}");
        }

        var issue = await PostedStock(new
        {
            kind = "Issue", date = "2026-12-03", warehouseCode = "WH1", toWarehouseCode = (string?)null, contraAccountCode = (string?)"5300", reference = "DEPT-IT", notes = (string?)null,
            lines = new[] { new { itemCode = "INK", quantity = 30m, unitCost = (decimal?)null } },
        });
        Assert.Equal([("1200", 0m, 360m), ("5300", 360m, 0m)], await JournalLines(issue.GetProperty("journalId").GetGuid()));

        await PostedStock(new
        {
            kind = "Transfer", date = "2026-12-04", warehouseCode = "WH1", toWarehouseCode = (string?)"WH2", contraAccountCode = (string?)null, reference = "TRF", notes = (string?)null,
            lines = new[] { new { itemCode = "INK", quantity = 20m, unitCost = (decimal?)null } },
        });
        Assert.Equal((100m, 1_200m), await Stock("WH1"));
        Assert.Equal((20m, 240m), await Stock("WH2"));

        var count = await PostedStock(new
        {
            kind = "Count", date = "2026-12-05", warehouseCode = "WH1", toWarehouseCode = (string?)null, contraAccountCode = (string?)null, reference = "STOCKTAKE", notes = (string?)null,
            lines = new[] { new { itemCode = "INK", quantity = 95m, unitCost = (decimal?)null } },
        });
        Assert.Equal([("1200", 0m, 60m), ("5900", 60m, 0m)], await JournalLines(count.GetProperty("journalId").GetGuid()));
        Assert.Equal((95m, 1_140m), await Stock("WH1"));

        var reorder = await Expect(await Maker.GetAsync("/api/v1/inv/reorder", Ct), HttpStatusCode.OK);
        Assert.Contains("INK", reorder.GetRawText(), StringComparison.Ordinal); // 115 on hand is below 120
        var moves = await Expect(await Maker.GetAsync("/api/v1/inv/items/INK/moves", Ct), HttpStatusCode.OK);
        Assert.True(moves.GetArrayLength() >= 6, moves.GetRawText());

        Assert.True(await SqlRefused("UPDATE inv.stock_documents SET date = '2026-01-01' WHERE reference = 'OPEN'"));
        Assert.True(await SqlRefused("UPDATE inv.stock_document_lines SET quantity = 1"));
        Assert.True(await SqlRefused("UPDATE inv.stock_moves SET quantity = 1"));
        Assert.True(await SqlRefused("DELETE FROM inv.stock_moves"));
        Assert.True(await SqlRefused("UPDATE inv.items SET code = 'INK2' WHERE code = 'INK'"));
        Assert.True(await SqlRefused("DELETE FROM inv.items WHERE code = 'INK'"));
    }

    [Fact]
    public async Task Asset_is_capitalised_depreciated_moved_and_disposed()
    {
        await SetUpAsync();
        await Expect(await Maker.PostAsJsonAsync("/api/v1/fa/categories", new
        {
            code = "VEH", name = "Motor vehicles", method = "StraightLine", usefulLifeMonths = (int?)60, annualRatePercent = (decimal?)null,
            assetAccountCode = "1500", accumulatedDepreciationAccountCode = "1590", depreciationExpenseAccountCode = "6500", disposalAccountCode = "6590",
        }, Ct), HttpStatusCode.Created);

        var asset = await Expect(await Maker.PostAsJsonAsync("/api/v1/fa/assets", new
        {
            categoryCode = "VEH", name = "Delivery van", description = (string?)null, location = "Nairobi", serialNumber = "KDA 123A",
            terms = new
            {
                acquisitionDate = "2026-11-20", cost = 1_200_000m, residualValue = 0m, fundingAccountCode = "2100",
                depreciationStartMonth = (string?)"2026-12-01", openingAccumulatedDepreciation = 0m, depreciatedToMonth = (string?)null,
            },
        }, Ct), HttpStatusCode.Created);
        var id = asset.GetProperty("id").GetGuid();
        Assert.Equal("maker", asset.GetProperty("changedBy").GetString());
        Assert.Contains("1500", (await Expect(await Maker.GetAsync("/api/v1/fa/accounts", Ct), HttpStatusCode.OK)).GetRawText(), StringComparison.Ordinal);
        Assert.NotEqual(HttpStatusCode.OK, (await Maker.PostAsJsonAsync($"/api/v1/fa/assets/{id}/approve", new { remarks = "mine" }, Ct)).StatusCode);
        var capitalised = await Approve($"fa/assets/{id}");
        Assert.Equal([("1500", 1_200_000m, 0m), ("2100", 0m, 1_200_000m)], await JournalLines(capitalised.GetProperty("journalId").GetGuid()));

        var schedule = await Expect(await Maker.GetAsync($"/api/v1/fa/assets/{id}/schedule", Ct), HttpStatusCode.OK);
        Assert.Equal(60, schedule.GetArrayLength());
        Assert.Equal((20_000m, 0m), (schedule[0].GetProperty("charge").GetDecimal(), schedule[59].GetProperty("netBookValue").GetDecimal()));

        var preview = await Expect(await Maker.GetAsync("/api/v1/fa/depreciation-runs/preview?month=2026-12-01", Ct), HttpStatusCode.OK);
        Assert.Equal(20_000m, preview.GetProperty("total").GetDecimal());
        var run = await Expect(await Maker.PostAsJsonAsync("/api/v1/fa/depreciation-runs", new { month = "2026-12-01" }, Ct), HttpStatusCode.Created);
        var runId = run.GetProperty("id").GetGuid();
        var runPosted = await Approve($"fa/depreciation-runs/{runId}");
        Assert.Equal([("1590", 0m, 20_000m), ("6500", 20_000m, 0m)], await JournalLines(runPosted.GetProperty("journalId").GetGuid()));
        var listed = (await Expect(await Maker.GetAsync("/api/v1/fa/depreciation-runs", Ct), HttpStatusCode.OK)).EnumerateArray().Single();
        Assert.Equal((20_000m, 0), (listed.GetProperty("total").GetDecimal(), listed.GetProperty("lines").GetArrayLength())); // the list leaves the lines out
        Assert.Equal(1, (await Expect(await Maker.GetAsync($"/api/v1/fa/depreciation-runs/{runId}", Ct), HttpStatusCode.OK)).GetProperty("lines").GetArrayLength());
        Assert.NotEqual(HttpStatusCode.Created, (await Maker.PostAsJsonAsync("/api/v1/fa/depreciation-runs", new { month = "2026-12-01" }, Ct)).StatusCode); // same month twice

        await Expect(await Maker.PostAsJsonAsync($"/api/v1/fa/assets/{id}/transfers", new { date = "2026-12-15", toLocation = "Mombasa", reason = "New depot" }, Ct), HttpStatusCode.OK);
        Assert.Equal("Mombasa", (await Expect(await Maker.GetAsync($"/api/v1/fa/assets/{id}", Ct), HttpStatusCode.OK)).GetProperty("location").GetString());

        var disposal = await Expect(await Maker.PostAsJsonAsync("/api/v1/fa/disposals", new
        {
            assetId = id, disposalDate = "2026-12-31", proceeds = 1_100_000m, proceedsAccountCode = (string?)"1010", reason = "Sold",
        }, Ct), HttpStatusCode.Created);
        var disposed = await Approve($"fa/disposals/{disposal.GetProperty("id").GetGuid()}");
        Assert.Equal(-80_000m, disposed.GetProperty("gainOrLoss").GetDecimal()); // NBV 1,180,000 sold for 1,100,000
        Assert.Equal([("1010", 1_100_000m, 0m), ("1500", 0m, 1_200_000m), ("1590", 20_000m, 0m), ("6590", 80_000m, 0m)],
            await JournalLines(disposed.GetProperty("journalId").GetGuid()));
        var after = await Expect(await Maker.GetAsync($"/api/v1/fa/assets/{id}", Ct), HttpStatusCode.OK);
        Assert.Equal("2026-12-31", after.GetProperty("disposedOn").GetString());
        Assert.NotEqual(HttpStatusCode.Created, (await Maker.PostAsJsonAsync("/api/v1/fa/disposals", new
        {
            assetId = id, disposalDate = "2026-12-31", proceeds = 1m, proceedsAccountCode = (string?)"1010", reason = "Again",
        }, Ct)).StatusCode);

        Assert.True(await SqlRefused($"UPDATE fa.assets SET cost = 1 WHERE id = '{id}'"));
        Assert.True(await SqlRefused($"UPDATE fa.assets SET disposed_on = NULL WHERE id = '{id}'"));
        Assert.True(await SqlRefused($"DELETE FROM fa.assets WHERE id = '{id}'"));
        Assert.True(await SqlRefused($"UPDATE fa.depreciation_runs SET total = 1 WHERE id = '{runId}'"));
        Assert.True(await SqlRefused("UPDATE fa.depreciation_run_lines SET amount = 1"));
        Assert.True(await SqlRefused("DELETE FROM fa.disposals"));
        Assert.True(await SqlRefused("UPDATE fa.asset_categories SET code = 'CAR' WHERE code = 'VEH'"));
    }
}
