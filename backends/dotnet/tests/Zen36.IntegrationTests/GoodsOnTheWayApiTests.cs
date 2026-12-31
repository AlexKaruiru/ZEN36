using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Inventory.Infrastructure;

namespace Zen36.IntegrationTests;

/// <summary>Goods on the way between warehouses: sent, received in parts and with differences, turned back.</summary>
[Trait("Category", "Integration")]
public sealed class GoodsOnTheWayApiTests(PostgresApiFixture fixture) : IClassFixture<PostgresApiFixture>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<JsonElement> Send(string user, HttpMethod method, string path, object? body, HttpStatusCode status, string? error = null)
    {
        using var client = fixture.Factory.CreateClient();
        client.DefaultRequestHeaders.Add(HttpCurrentUser.DevUserHeader, user);
        using var request = new HttpRequestMessage(method, "/api/v1/" + path) { Content = body is null ? null : JsonContent.Create(body) };
        var response = await client.SendAsync(request, Ct);
        var text = await response.Content.ReadAsStringAsync(Ct);
        Assert.True(status == response.StatusCode, $"{path}: {(int)response.StatusCode} {text}");
        var json = text.Length == 0 ? default : JsonDocument.Parse(text).RootElement.Clone();
        if (error is not null)
        {
            Assert.Equal(error, json.GetProperty("code").GetString());
        }

        return json;
    }

    private Task<JsonElement> Get(string path) => Send("maker", HttpMethod.Get, path, null, HttpStatusCode.OK);

    private Task<JsonElement> Created(string path, object body) => Send("maker", HttpMethod.Post, path, body, HttpStatusCode.Created);

    private Task<JsonElement> Approve(string path, JsonElement made) => Send("checker", HttpMethod.Post, $"{path}/{made.GetProperty("id").GetGuid()}/approve", new { remarks = "ok" }, HttpStatusCode.OK);

    private Task Refused(string path, object body, HttpStatusCode status, string error) => Send("maker", HttpMethod.Post, path, body, status, error);

    private async Task<JsonElement> Moved(object doc) => await Approve("inv/stock-documents", await Created("inv/stock-documents", doc));

    private static object Doc(string kind, string date, object[] lines, string? to = null, bool travels = false) =>
        new { kind, date, warehouseCode = "MAIN", toWarehouseCode = to, contraAccountCode = kind == "Receipt" ? "3000" : null, lines, travels };

    private static object Arrival(JsonElement transfer, string date, object[] lines, string? warehouseCode = null) =>
        new { transferId = transfer.GetProperty("id").GetGuid(), date, warehouseCode, lines };

    private static object L(string itemCode, decimal quantity, decimal missing, object[]? batches = null) => new { itemCode, quantity, missing, batches };

    private async Task<string> Stock(string item) =>
        string.Join(", ", (await Get("inv/balances?itemCode=" + item)).EnumerateArray()
            .Select(b => $"{b.GetProperty("warehouseCode").GetString()} {b.GetProperty("quantity").GetDecimal():0.##} {b.GetProperty("value").GetDecimal():0.##}"));

    private async Task<string> Way(JsonElement transfer) =>
        string.Join(", ", (await Get($"inv/on-the-way/{transfer.GetProperty("id").GetGuid()}")).GetProperty("lines").EnumerateArray().Select(l =>
            string.Join(" ", new[] { "itemCode", "sent", "arrived", "missing", "waiting", "left" }.Select(f => l.GetProperty(f).ValueKind == JsonValueKind.String ? l.GetProperty(f).GetString() : $"{l.GetProperty(f).GetDecimal():0.##}"))));

    private async Task<bool> SqlRefused(string sql)
    {
        using var scope = fixture.Factory.Services.CreateScope();
        try
        {
            await scope.ServiceProvider.GetRequiredService<InventoryDbContext>().Database.ExecuteSqlRawAsync(sql, Ct);
            return false;
        }
        catch (PostgresException)
        {
            return true;
        }
    }

    [Fact]
    public async Task Goods_are_sent_received_with_differences_and_turned_back()
    {
        await TradingSetup();
        const string Arrivals = "inv/arrivals";
        await Moved(Doc("Receipt", "2026-12-01",
        [
            new { itemCode = "SUGAR", quantity = 100m, unitCost = 150m },
            new { itemCode = "MILK", quantity = 30m, unitCost = 50m, batches = new object[] { new { batch = "A", expiryDate = "2027-01-10", quantity = 10m }, new { batch = "B", expiryDate = "2027-02-10", quantity = 20m } } },
        ]));

        object[] load = [new { itemCode = "SUGAR", quantity = 40m }, new { itemCode = "MILK", quantity = 15m }];
        await Refused("inv/stock-documents", new { kind = "Receipt", date = "2026-12-02", warehouseCode = "MAIN", contraAccountCode = "3000", lines = new[] { new { itemCode = "SUGAR", quantity = 1m, unitCost = 1m } }, travels = true },
            HttpStatusCode.BadRequest, "inv.travels_invalid");
        var made = await Created("inv/stock-documents", Doc("Transfer", "2026-12-02", load, "SHOP", travels: true));
        await Refused(Arrivals, Arrival(made, "2026-12-03", [L("SUGAR", 1, 0)]), HttpStatusCode.UnprocessableEntity, "inv.not_travelling"); // not approved: it did not leave
        var sent = await Approve("inv/stock-documents", made);
        Assert.True(sent.GetProperty("travels").GetBoolean());
        Assert.Equal(JsonValueKind.Null, sent.GetProperty("journalId").ValueKind);
        Assert.Equal("IN-TRANSIT 40 6000, MAIN 60 9000", await Stock("SUGAR"));
        Assert.Equal("MILK 15 0 0 0 15, SUGAR 40 0 0 0 40", await Way(sent));
        Assert.Equal(6750m, Assert.Single((await Get("inv/on-the-way")).EnumerateArray()).GetProperty("value").GetDecimal());

        // Nobody works with the goods while they are on the way.
        await Refused("inv/stock-documents", Doc("Transfer", "2026-12-03", load, "IN-TRANSIT"), HttpStatusCode.UnprocessableEntity, "inv.warehouse_is_transit");
        await Send("maker", HttpMethod.Put, "inv/warehouses/IN-TRANSIT", new { name = "x", isActive = false }, HttpStatusCode.UnprocessableEntity, "inv.warehouse_has_stock");

        await Refused(Arrivals, Arrival(sent, "2026-12-01", [L("SUGAR", 1, 0)]), HttpStatusCode.UnprocessableEntity, "inv.arrival_too_early");
        await Refused(Arrivals, Arrival(sent, "2026-12-03", [L("SUGAR", 41, 0)]), HttpStatusCode.UnprocessableEntity, "inv.arrival_too_much");
        await Refused(Arrivals, Arrival(sent, "2026-12-03", [L("SUGAR", 1, 0)], "DEPOT"), HttpStatusCode.UnprocessableEntity, "inv.arrival_warehouse");
        await Refused(Arrivals, Arrival(sent, "2026-12-03", [L("MILK", 3, 0, [new { batch = "B", quantity = 2m, missing = 0m }])]), HttpStatusCode.BadRequest, "inv.arrival_invalid");

        // First lorry: 30 of sugar in, 2 torn; of the milk batch B only. What is entered cannot be entered twice while it waits.
        var first = await Created(Arrivals, Arrival(sent, "2026-12-03", [L("SUGAR", 30, 2), L("MILK", 4, 1, [new { batch = "B", quantity = 4m, missing = 1m }])]));
        Assert.Equal("SA-000001", first.GetProperty("number").GetString());
        Assert.Equal("MILK 15 0 0 5 10, SUGAR 40 0 0 32 8", await Way(sent));
        await Refused(Arrivals, Arrival(sent, "2026-12-03", [L("SUGAR", 9, 0)]), HttpStatusCode.UnprocessableEntity, "inv.arrival_too_much");
        await Send("maker", HttpMethod.Post, $"inv/stock-documents/{first.GetProperty("id").GetGuid()}/approve", new { }, HttpStatusCode.UnprocessableEntity);
        var arrived = await Approve("inv/stock-documents", first);
        Assert.Equal((sent.GetProperty("id").GetGuid(), sent.GetProperty("number").GetString()), (arrived.GetProperty("transferId").GetGuid(), arrived.GetProperty("reference").GetString()));
        Assert.Equal("IN-TRANSIT 8 1200, MAIN 60 9000, SHOP 30 4500", await Stock("SUGAR"));
        Assert.Equal("IN-TRANSIT 10 500, MAIN 15 750, SHOP 4 200", await Stock("MILK"));
        var journal = await Get($"ledger/journals/{arrived.GetProperty("journalId").GetGuid()}");
        Assert.Equal("5900 350 0, 1200 0 350", string.Join(", ", journal.GetProperty("lines").EnumerateArray().Select(l =>
            $"{l.GetProperty("accountCode").GetString()} {l.GetProperty("debit").GetDecimal():0.##} {l.GetProperty("credit").GetDecimal():0.##}")));

        // The rest is turned back; the milk is batch A, taken by itself.
        var back = await Approve("inv/stock-documents", await Created(Arrivals, Arrival(sent, "2026-12-05", [L("SUGAR", 8, 0), L("MILK", 10, 0)], "MAIN")));
        Assert.Equal(JsonValueKind.Null, back.GetProperty("journalId").ValueKind);
        Assert.Equal("MAIN 68 10200, SHOP 30 4500", await Stock("SUGAR"));
        Assert.Equal("A 10, B 15", string.Join(", ", (await Get("inv/batches?itemCode=MILK&warehouseCode=MAIN")).EnumerateArray()
            .Select(b => $"{b.GetProperty("batch").GetString()} {b.GetProperty("quantity").GetDecimal():0.##}")));
        Assert.Empty((await Get("inv/on-the-way")).EnumerateArray());
        Assert.Equal(2, (await Get($"inv/on-the-way/{sent.GetProperty("id").GetGuid()}")).GetProperty("arrivals").GetArrayLength());

        // A transfer without travelling is there at once, as before.
        await Moved(Doc("Transfer", "2026-12-06", [new { itemCode = "SUGAR", quantity = 1m }], "SHOP"));
        Assert.Equal("MAIN 67 10050, SHOP 31 4650", await Stock("SUGAR"));
        Assert.True(await SqlRefused("UPDATE inv.stock_document_lines SET missing = 5"));
        Assert.True(await SqlRefused("UPDATE inv.warehouses SET is_transit = false"));
    }

    private async Task TradingSetup()
    {
        foreach (var (code, type) in new[] { ("1200", "Asset"), ("3000", "Equity"), ("5900", "Expense") })
        {
            await Created("ledger/accounts", new { code, name = $"Account {code}", type });
        }

        await Created("ledger/currencies", new { code = "KES", name = "Kenya shilling", decimalPlaces = 2, isBase = true });
        foreach (var code in new[] { "MAIN", "SHOP", "DEPOT" })
        {
            await Created("inv/warehouses", new { code, name = code });
        }

        foreach (var (code, tracksBatches) in new[] { ("SUGAR", false), ("MILK", true) })
        {
            await Created("inv/items", new { code, name = code, unit = "pkt", inventoryAccountCode = "1200", adjustmentAccountCode = "5900", tracksBatches });
        }
    }
}
