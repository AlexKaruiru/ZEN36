using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Inventory.Infrastructure;

namespace Zen36.IntegrationTests;

/// <summary>Batches and expiry dates on PostgreSQL: from the supplier, through stock, to the customer and back.</summary>
[Trait("Category", "Integration")]
public sealed class BatchApiTests(PostgresApiFixture fixture) : IClassFixture<PostgresApiFixture>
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

    private static object B(string batch, string? expiryDate, decimal quantity) => new { batch, expiryDate, quantity };

    private static object Doc(string kind, string date, decimal quantity, object[]? batches, string item = "MILK", string? to = null) => new
    {
        kind, date, warehouseCode = "MAIN", toWarehouseCode = to, contraAccountCode = kind switch { "Receipt" => "3000", "Issue" => "5900", _ => null },
        lines = new[] { new { itemCode = item, quantity, unitCost = kind == "Receipt" ? 50m : (decimal?)null, batches } },
    };

    private Task Refused(object doc, string error, HttpStatusCode status = HttpStatusCode.BadRequest) => Send("maker", HttpMethod.Post, "inv/stock-documents", doc, status, error);

    private async Task<JsonElement> Moved(object doc) => await Approve("inv/stock-documents", await Created("inv/stock-documents", doc));

    private static string Text(JsonElement batches) =>
        string.Join(", ", batches.EnumerateArray().Select(b => $"{b.GetProperty("batch").GetString()} {b.GetProperty("quantity").GetDecimal():0.##}"));

    private static string Taken(JsonElement document) => Text(document.GetProperty("lines")[0].GetProperty("batches"));

    private async Task<string> Held(string warehouse = "MAIN") => Text(await Get($"inv/batches?itemCode=milk&warehouseCode={warehouse}"));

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
    public async Task What_expires_first_goes_first_and_a_batch_is_traced_from_supplier_to_customer()
    {
        foreach (var (code, type) in new[] { ("1010", "Asset"), ("1100", "Asset"), ("1200", "Asset"), ("2100", "Liability"), ("2150", "Liability"), ("3000", "Equity"), ("4000", "Income"), ("5100", "Expense"), ("5900", "Expense") })
        {
            await Created("ledger/accounts", new { code, name = $"Account {code}", type });
        }

        await Created("ledger/currencies", new { code = "KES", name = "Kenya shilling", decimalPlaces = 2, isBase = true });
        await Created("ledger/ap/suppliers", new { code = "S1", name = "Highland Dairies", currencyCode = "KES", payableAccountCode = "2100", paymentTermsDays = 30 });
        await Created("ledger/ar/customers", new { code = "C1", name = "City School", currencyCode = "KES", receivableAccountCode = "1100", paymentTermsDays = 30 });
        await Created("inv/warehouses", new { code = "MAIN", name = "Main store" });
        await Created("inv/warehouses", new { code = "SHOP", name = "Shop" });
        object Item(string code, bool tracksBatches) => new { code, name = code, unit = "pkt", inventoryAccountCode = "1200", adjustmentAccountCode = "5900", tracksBatches };
        Assert.True((await Created("inv/items", Item("MILK", true))).GetProperty("tracksBatches").GetBoolean());
        await Created("inv/items", Item("CUP", false));

        // What has to be given, said when it is entered.
        await Refused(Doc("Receipt", "2026-12-01", 10m, null), "inv.batches_required");
        await Refused(Doc("Receipt", "2026-12-01", 10m, [B("A1", "2099-01-31", 9m)]), "inv.batches_invalid");
        await Refused(Doc("Receipt", "2026-12-01", 10m, [B("A1", "2099-01-31", 5m), B("a1 ", "2099-01-31", 5m)]), "inv.batches_invalid");
        await Refused(Doc("Receipt", "2026-12-01", 10m, [B("A1", "2099-01-31", 10m)], "CUP"), "inv.batches_not_allowed");
        await Refused(Doc("Receipt", "2026-12-01", 10m, [B("A1", "2026-11-30", 10m)]), "inv.batch_already_expired", HttpStatusCode.UnprocessableEntity);

        // OLD expires on the 10th; a waiting document gets other batches before it is approved.
        var waiting = await Created("inv/stock-documents", Doc("Receipt", "2026-12-01", 5m, [B("WRONG", null, 5m)]));
        await Send("maker", HttpMethod.Put, $"inv/stock-documents/{waiting.GetProperty("id").GetGuid()}",
            Doc("Receipt", "2026-12-01", 30m, [B("new", "2099-06-30", 20m), B("old", "2026-12-10", 10m)]), HttpStatusCode.OK);
        Assert.Equal("OLD 10, NEW 20", Taken(await Approve("inv/stock-documents", waiting)));
        await Refused(Doc("Receipt", "2026-12-02", 1m, [B("NEW", "2099-07-31", 1m)]), "inv.batch_expiry_differs", HttpStatusCode.UnprocessableEntity);
        await Moved(Doc("Receipt", "2026-12-02", 7m, [B("KEEPS", null, 7m)]));
        Assert.Equal("OLD 10, NEW 20, KEEPS 7", await Held());
        await Send("maker", HttpMethod.Put, "inv/items/MILK", new { name = "Milk", unit = "pkt", isActive = true, inventoryAccountCode = "1200", adjustmentAccountCode = "5900", tracksBatches = false },
            HttpStatusCode.UnprocessableEntity, "inv.item_has_stock");
        Assert.True((await Send("maker", HttpMethod.Put, "inv/items/MILK", new { name = "Milk", unit = "pkt", isActive = true, inventoryAccountCode = "1200", adjustmentAccountCode = "5900" }, HttpStatusCode.OK))
            .GetProperty("tracksBatches").GetBoolean()); // left out: stays

        // First expired, first out; after the 10th OLD stays behind, unless it is named.
        Assert.Equal("OLD 4", Taken(await Moved(Doc("Issue", "2026-12-10", 4m, null))));
        Assert.Equal("NEW 3", Taken(await Moved(Doc("Transfer", "2026-12-11", 3m, null, to: "SHOP"))));
        Assert.Equal("NEW 3", await Held("SHOP"));
        var tooMany = await Created("inv/stock-documents", Doc("Issue", "2026-12-11", 25m, null)); // 30 on hand, 6 of them expired
        await Send("checker", HttpMethod.Post, $"inv/stock-documents/{tooMany.GetProperty("id").GetGuid()}/approve", new { }, HttpStatusCode.UnprocessableEntity, "inv.rest_expired");
        var short7 = await Created("inv/stock-documents", Doc("Issue", "2026-12-11", 7m, [B("OLD", null, 7m)]));
        await Send("checker", HttpMethod.Post, $"inv/stock-documents/{short7.GetProperty("id").GetGuid()}/approve", new { }, HttpStatusCode.UnprocessableEntity, "inv.batch_short");
        await Moved(Doc("Issue", "2026-12-11", 5m, [B("OLD", null, 5m)])); // thrown away

        var expired = await Get("inv/batches?expiringInDays=0");
        Assert.Equal("OLD 1", Text(expired));
        Assert.True(expired[0].GetProperty("daysLeft").GetInt32() < 0);
        Assert.Equal(50m, expired[0].GetProperty("value").GetDecimal());

        // Counted: the last OLD is gone, one NEW too many, and a batch nobody knew.
        await Moved(Doc("Count", "2026-12-12", 27m, [B("NEW", "2099-06-30", 18m), B("KEEPS", null, 7m), B("FOUND", "2099-05-31", 2m)]));
        Assert.Equal("FOUND 2, NEW 18, KEEPS 7", await Held());
        Assert.Equal(27m, (await Get("inv/balances?itemCode=MILK&warehouseCode=MAIN"))[0].GetProperty("quantity").GetDecimal());
        await Moved(Doc("Issue", "2026-12-12", 27m, null));

        // Bought: the goods receipt carries the batches; part goes back to the supplier.
        var order = await Created("proc/purchase-orders", new
        {
            supplierCode = "S1", orderDate = "2026-12-13", warehouseCode = "MAIN", lines = new[] { new { itemCode = "MILK", description = "Milk", quantity = 40m, unitPrice = 60m } },
        });
        await Approve("proc/purchase-orders", order);
        Assert.True((await Get("proc/choices")).GetProperty("items").EnumerateArray().Single(i => i.GetProperty("code").GetString() == "MILK").GetProperty("tracksBatches").GetBoolean());
        object Goods(object[]? batches) => new { orderId = order.GetProperty("id").GetGuid(), date = "2026-12-13", lines = new[] { new { lineNo = 1, quantity = 40m, batches } } };
        await Send("maker", HttpMethod.Post, "proc/goods-receipts", Goods(null), HttpStatusCode.BadRequest, "inv.batches_required");
        await Send("maker", HttpMethod.Post, "proc/goods-receipts", Goods([B("NEW", "2099-01-01", 40m)]), HttpStatusCode.UnprocessableEntity, "inv.batch_expiry_differs");
        var goods = await Approve("proc/goods-receipts", await Created("proc/goods-receipts", Goods([B("LATE", "2099-12-31", 25m), B("SOON", "2099-02-28", 15m)])));
        Assert.Equal("SOON 15, LATE 25", Taken(goods));
        Assert.Equal(JsonValueKind.Null, goods.GetProperty("postingError").ValueKind);
        var sentBack = await Approve("proc/returns", await Created("proc/returns", new { receiptId = goods.GetProperty("id").GetGuid(), date = "2026-12-14", reason = "Leaking", lines = new[] { new { lineNo = 1, quantity = 5m } } }));
        Assert.Equal(JsonValueKind.Null, sentBack.GetProperty("postingError").ValueKind);
        Assert.Equal("SOON 15, LATE 20", await Held());

        // Sold: 15 SOON and 5 LATE; what comes back goes to the batches it left from, never more than left.
        var sale = await Created("sales/sales-orders", new
        {
            customerCode = "C1", orderDate = "2026-12-15", warehouseCode = "MAIN", lines = new[] { new { itemCode = "MILK", incomeAccountCode = "4000", description = "Milk", quantity = 20m, unitPrice = 80m } },
        });
        await Approve("sales/sales-orders", sale);
        var delivery = await Approve("sales/deliveries", await Created("sales/deliveries", new { orderId = sale.GetProperty("id").GetGuid(), date = "2026-12-15", lines = new[] { new { lineNo = 1, quantity = 20m } } }));
        Assert.Equal(JsonValueKind.Null, delivery.GetProperty("postingError").ValueKind);
        Assert.Equal("LATE 15", await Held());
        foreach (var (quantity, after) in new[] { (4m, "LATE 19"), (3m, "SOON 2, LATE 20") })
        {
            var back = await Approve("sales/returns", await Created("sales/returns", new
            {
                deliveryId = delivery.GetProperty("id").GetGuid(), date = "2026-12-16", reason = "Too many", lines = new[] { new { lineNo = 1, quantity, toStock = true } },
            }));
            Assert.Equal(JsonValueKind.Null, back.GetProperty("postingError").ValueKind);
            Assert.Equal(after, await Held());
        }

        // The recall.
        var trail = await Get("inv/batch-moves?itemCode=milk&batch=soon");
        Assert.Equal(["Receipt 15 Highland Dairies", "Issue -15 City School", "Receipt 2 City School"],
            trail.EnumerateArray().Select(m => $"{m.GetProperty("kind").GetString()} {m.GetProperty("quantity").GetDecimal():0.##} {m.GetProperty("party").GetString()}").ToList());
        Assert.Equal(delivery.GetProperty("number").GetString(), trail[1].GetProperty("reference").GetString());
        await Send("maker", HttpMethod.Get, "inv/batch-moves?itemCode=milk&batch=nope", null, HttpStatusCode.NotFound, "inv.batch_not_found");

        // The till offers only what has not expired.
        await Moved(Doc("Receipt", "2026-12-17", 9m, [B("SHORT", "2026-12-18", 9m)]));
        await Created("pos/tills", new { code = "T1", name = "Front", warehouseCode = "MAIN", cashAccountCode = "1010" });
        var offered = (await Get("pos/tills/T1/catalog")).GetProperty("items").EnumerateArray().Single(i => i.GetProperty("code").GetString() == "MILK");
        Assert.Equal(22m, offered.GetProperty("quantity").GetDecimal());

        // Batches and stock always add up, and the trail cannot be changed.
        Assert.True(await SqlRefused("UPDATE inv.stock_batches SET expiry_date = '2099-12-31' WHERE code = 'SHORT'"));
        Assert.True(await SqlRefused("DELETE FROM inv.batch_moves"));
        Assert.True(await SqlRefused("UPDATE inv.batch_balances SET quantity = -1"));
        Assert.True(await SqlRefused("DELETE FROM inv.stock_document_line_batches"));
        using var scope = fixture.Factory.Services.CreateScope();
        var apart = await scope.ServiceProvider.GetRequiredService<InventoryDbContext>().Database.SqlQueryRaw<int>("""
            SELECT count(*)::int AS "Value" FROM inv.stock_balances s JOIN inv.items i ON i.id = s.item_id AND i.tracks_batches
            WHERE s.quantity <> (SELECT coalesce(sum(b.quantity), 0) FROM inv.batch_balances b WHERE b.item_id = s.item_id AND b.warehouse_id = s.warehouse_id)
               OR s.quantity <> (SELECT coalesce(sum(m.quantity), 0) FROM inv.batch_moves m WHERE m.item_id = s.item_id AND m.warehouse_id = s.warehouse_id)
            """).SingleAsync(Ct);
        Assert.Equal(0, apart);
    }
}
