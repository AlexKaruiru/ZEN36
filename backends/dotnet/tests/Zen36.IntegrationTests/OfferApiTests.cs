using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Zen36.Infrastructure.Common.Security;

namespace Zen36.IntegrationTests;

/// <summary>An offer from its approval to the receipt on PostgreSQL: worked out by the server, before tax, and gone the moment it is stopped.</summary>
[Trait("Category", "Integration")]
public sealed class OfferApiTests(PostgresApiFixture fixture) : IClassFixture<PostgresApiFixture>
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

    private Task<JsonElement> Created(string path, object body) => Send("maker", HttpMethod.Post, path, body, HttpStatusCode.Created);

    private static object Offer(string name, string kind, decimal value, int? quantity = null, int? free = null, string[]? items = null, string[]? groups = null) =>
        new { name, kind, value, quantity, freeQuantity = free, firstDay = "2020-01-01", lastDay = "2099-12-31", items, groups };

    private static string? State(JsonElement offer) => offer.GetProperty("state").GetString();

    [Fact]
    public async Task An_offer_runs_once_approved_and_comes_off_the_receipt_before_tax()
    {
        foreach (var (code, type) in new[] { ("1010", "Asset"), ("1200", "Asset"), ("1300", "Asset"), ("2200", "Liability"), ("5900", "Expense") })
        {
            await Created("ledger/accounts", new { code, name = $"Account {code}", type });
        }

        await Created("ledger/currencies", new { code = "KES", name = "Kenya shilling", decimalPlaces = 2, isBase = true });
        await Created("ledger/tax-codes", new { code = "V16", name = "VAT 16%", rate = 16m, outputAccountCode = "2200", inputAccountCode = "1300" });
        await Send("checker", HttpMethod.Post, "ledger/tax-codes/V16/approve", new { remarks = "ok" }, HttpStatusCode.OK);
        await Created("inv/warehouses", new { code = "SHOP", name = "Shop" });
        await Created("inv/item-groups", new { code = "SNACKS", name = "Snacks" });
        foreach (var (code, price) in new[] { ("CRISPS", 50m), ("NUTS", 35m), ("BREAD", 60m) })
        {
            await Created("inv/items", new { code, name = code, unit = "pc", inventoryAccountCode = "1200", adjustmentAccountCode = "5900", groupCode = code == "BREAD" ? null : "SNACKS", price, taxCode = "V16" });
        }

        await Created("pos/payment-methods", new { code = "CASH", name = "Cash", kind = "Cash" });
        await Created("pos/tills", new { code = "T1", name = "Front", warehouseCode = "SHOP", cashAccountCode = "1010" });
        var shift = (await Created("pos/shifts", new { tillCode = "T1", cashier = "maker", openingFloat = 0m })).GetProperty("id").GetGuid();
        Task<JsonElement> Sell(string reference) => Created("pos/sales", new
        {
            shiftId = shift, clientReference = reference, payments = new[] { new { methodCode = "CASH", amount = 200m } },
            lines = new[]
            {
                new { itemCode = "CRISPS", description = "Crisps", quantity = 2m, unitPrice = 50m, taxCode = "V16" },
                new { itemCode = "NUTS", description = "Nuts", quantity = 1m, unitPrice = 35m, taxCode = "V16" },
                new { itemCode = "BREAD", description = "Bread", quantity = 1m, unitPrice = 60m, taxCode = "V16" },
            },
        });

        await Send("maker", HttpMethod.Post, "inv/offers", Offer("Three", "SetPrice", 100m), HttpStatusCode.BadRequest, "inv.offer_value_invalid");
        await Send("maker", HttpMethod.Post, "inv/offers", Offer("Three", "SetPrice", 100m, 3, groups: ["TOYS"]), HttpStatusCode.NotFound, "inv.group_not_found");
        await Send("maker", HttpMethod.Post, "inv/offers", Offer("Three", "SetPrice", 100m, 3, items: ["GHOST"]), HttpStatusCode.NotFound, "inv.item_not_found");

        var three = await Created("inv/offers", Offer("Three snacks for 100", "SetPrice", 100m, 3, groups: ["snacks"]));
        var path = $"inv/offers/{three.GetProperty("id").GetGuid()}";
        Assert.Equal(("OFF-000001", "Waiting", 7), (three.GetProperty("code").GetString(), State(three), three.GetProperty("days").GetArrayLength()));
        Assert.Equal(195m, (await Sell("a")).GetProperty("total").GetDecimal()); // not approved yet
        await Send("maker", HttpMethod.Post, path + "/approve", null, HttpStatusCode.UnprocessableEntity, "audit.maker_cannot_check");
        Assert.Equal("Running", State(await Send("checker", HttpMethod.Post, path + "/approve", null, HttpStatusCode.OK)));

        var sale = await Sell("b");
        Assert.Equal((160m, 40m), (sale.GetProperty("total").GetDecimal(), sale.GetProperty("change").GetDecimal()));
        var crisps = sale.GetProperty("lines")[0];
        Assert.Equal((25.93m, 74.07m, "OFF-000001", "Three snacks for 100"),
            (crisps.GetProperty("discount").GetDecimal(), crisps.GetProperty("gross").GetDecimal(), crisps.GetProperty("offerCode").GetString(), crisps.GetProperty("offerName").GetString()));
        Assert.Equal(74.07m, crisps.GetProperty("net").GetDecimal() + crisps.GetProperty("tax").GetDecimal());
        Assert.Equal(9.07m, sale.GetProperty("lines")[1].GetProperty("discount").GetDecimal());
        Assert.Equal(JsonValueKind.Null, sale.GetProperty("lines")[2].GetProperty("offerCode").ValueKind);

        var catalog = await Send("maker", HttpMethod.Get, "pos/tills/T1/catalog", null, HttpStatusCode.OK);
        var offered = catalog.GetProperty("offers")[0];
        Assert.Equal(("SetPrice", "SNACKS", 180), (offered.GetProperty("kind").GetString(), offered.GetProperty("groups")[0].GetString(), catalog.GetProperty("utcOffset").GetInt32()));

        // Corrected: it waits again, and the receipts keep what they had. Its item list is changed row by row.
        var corrected = await Send("maker", HttpMethod.Put, path, Offer("Bread for less", "AmountOff", 10m, items: ["bread", "NUTS"], groups: ["SNACKS"]), HttpStatusCode.OK);
        Assert.Equal(("Waiting", 2), (State(corrected), corrected.GetProperty("items").GetArrayLength()));
        Assert.Equal(195m, (await Sell("c")).GetProperty("total").GetDecimal());
        await Send("checker", HttpMethod.Post, path + "/approve", null, HttpStatusCode.OK);
        Assert.Equal(155m, (await Sell("d")).GetProperty("total").GetDecimal());

        Assert.Equal("Stopped", State(await Send("maker", HttpMethod.Post, path + "/stop", null, HttpStatusCode.OK)));
        await Send("maker", HttpMethod.Post, path + "/stop", null, HttpStatusCode.UnprocessableEntity, "inv.offer_not_running");
        await Send("maker", HttpMethod.Put, path, Offer("Again", "PercentOff", 5m), HttpStatusCode.UnprocessableEntity, "inv.offer_stopped");
        Assert.Equal(195m, (await Sell("e")).GetProperty("total").GetDecimal());

        var refused = await Created("inv/offers", Offer("Half price", "PercentOff", 50m));
        Assert.Equal("Rejected", State(await Send("checker", HttpMethod.Post, $"inv/offers/{refused.GetProperty("id").GetGuid()}/reject", new { remarks = "too much" }, HttpStatusCode.OK)));
        Assert.Equal(2, (await Send("maker", HttpMethod.Get, "inv/offers", null, HttpStatusCode.OK)).GetArrayLength());
    }
}
