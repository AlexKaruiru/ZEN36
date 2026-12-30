using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Zen36.Infrastructure.Common.Security;

namespace Zen36.IntegrationTests;

/// <summary>Item groups, price and tax, barcodes and packs on PostgreSQL, down to a till that sells a crate and takes its bottles from stock.</summary>
[Trait("Category", "Integration")]
public sealed class ItemSellingApiTests(PostgresApiFixture fixture) : IClassFixture<PostgresApiFixture>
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

    private Task<JsonElement> Selling(object body, HttpStatusCode status = HttpStatusCode.OK, string? error = null) =>
        Send("maker", HttpMethod.Put, "inv/items/soda/selling", body, status, error);

    private static object Item(string code, string? group = null, decimal? price = null, string? tax = null, string? barcode = null) =>
        new { code, name = code, unit = "btl", inventoryAccountCode = "1200", adjustmentAccountCode = "5900", groupCode = group, price, taxCode = tax, barcode };

    [Fact]
    public async Task An_item_gets_its_group_price_barcodes_and_packs_and_the_till_sells_a_crate()
    {
        foreach (var (code, type) in new[] { ("1010", "Asset"), ("1200", "Asset"), ("1300", "Asset"), ("2200", "Liability"), ("3000", "Equity"), ("5900", "Expense") })
        {
            await Created("ledger/accounts", new { code, name = $"Account {code}", type });
        }

        await Created("ledger/currencies", new { code = "KES", name = "Kenya shilling", decimalPlaces = 2, isBase = true });
        await Created("ledger/tax-codes", new { code = "V16", name = "VAT 16%", rate = 16m, outputAccountCode = "2200", inputAccountCode = "1300" });
        await Send("checker", HttpMethod.Post, "ledger/tax-codes/V16/approve", new { remarks = "ok" }, HttpStatusCode.OK);
        await Created("inv/warehouses", new { code = "SHOP", name = "Shop" });

        await Created("inv/item-groups", new { code = "drinks", name = "Drinks" });
        await Send("maker", HttpMethod.Post, "inv/item-groups", new { code = "DRINKS", name = "Again" }, HttpStatusCode.Conflict, "inv.group_exists");
        await Send("maker", HttpMethod.Post, "inv/items", Item("SODA", "FOOD"), HttpStatusCode.NotFound, "inv.group_not_found");
        await Send("maker", HttpMethod.Post, "inv/items", Item("SODA", tax: "V8"), HttpStatusCode.UnprocessableEntity, "inv.tax_code_unusable");
        Assert.Equal("V16", (await Send("maker", HttpMethod.Get, "inv/tax-codes", null, HttpStatusCode.OK))[0].GetProperty("code").GetString());
        var soda = await Created("inv/items", Item("SODA", "drinks", 58m, "v16", "6161100"));
        Assert.Equal(("DRINKS", 58m, "V16", "6161100"),
            (soda.GetProperty("groupCode").GetString(), soda.GetProperty("price").GetDecimal(), soda.GetProperty("taxCode").GetString(), soda.GetProperty("barcodes")[0].GetString()));

        // One barcode, one item; and never the code of another.
        await Send("maker", HttpMethod.Post, "inv/items", Item("WATER", barcode: "6161100"), HttpStatusCode.Conflict, "inv.barcode_taken");
        await Created("inv/items", Item("WATER"));
        await Selling(new { barcodes = new[] { "water" } }, HttpStatusCode.Conflict, "inv.barcode_taken");
        await Send("maker", HttpMethod.Post, "inv/items", Item("6161100"), HttpStatusCode.Conflict, "inv.barcode_taken");
        await Selling(new { price = 58.005m }, HttpStatusCode.BadRequest, "inv.price_invalid");

        object[] packs = [new { name = "Crate", quantity = 24m, price = (decimal?)1300m, barcodes = new[] { "6161124" } }, new { name = "Six", quantity = 6m, price = (decimal?)null, barcodes = Array.Empty<string>() }];
        await Selling(new { groupCode = "DRINKS", price = 58m, taxCode = "V16", barcodes = new[] { "6161100", "6161101" }, packs });
        // Again with the crate's barcode on the bottle and another size: the same rows, changed.
        await Selling(new { groupCode = "DRINKS", price = 58m, taxCode = "V16", barcodes = new[] { "6161124" }, packs = new[] { new { name = "Crate", quantity = 12m } } });
        await Selling(new { groupCode = "DRINKS", price = 58m, taxCode = "V16", barcodes = new[] { "6161100" }, packs });
        var stored = await Send("maker", HttpMethod.Get, "inv/items/SODA", null, HttpStatusCode.OK);
        Assert.Equal(["Six 6", "Crate 24"], stored.GetProperty("packs").EnumerateArray().Select(p => $"{p.GetProperty("name").GetString()} {p.GetProperty("quantity").GetDecimal():0}").ToList());

        // A group out of use: the item keeps it, another cannot get it.
        await Send("maker", HttpMethod.Put, "inv/item-groups/drinks", new { name = "Cold drinks", isActive = false }, HttpStatusCode.OK);
        await Selling(new { groupCode = "DRINKS", price = 58m, taxCode = "V16", barcodes = new[] { "6161100" }, packs });
        await Send("maker", HttpMethod.Put, "inv/items/WATER/selling", new { groupCode = "DRINKS" }, HttpStatusCode.NotFound, "inv.group_not_found");

        var receipt = await Created("inv/stock-documents", new
        {
            kind = "Receipt", date = "2026-12-01", warehouseCode = "SHOP", contraAccountCode = "3000", reference = "OPEN", lines = new[] { new { itemCode = "SODA", quantity = 100m, unitCost = 30m } },
        });
        await Send("checker", HttpMethod.Post, $"inv/stock-documents/{receipt.GetProperty("id").GetGuid()}/approve", new { remarks = "ok" }, HttpStatusCode.OK);
        await Created("pos/payment-methods", new { code = "CASH", name = "Cash", kind = "Cash" });
        await Created("pos/tills", new { code = "T1", name = "Front", warehouseCode = "SHOP", cashAccountCode = "1010" });
        var shift = (await Created("pos/shifts", new { tillCode = "T1", cashier = "maker", openingFloat = 0m })).GetProperty("id").GetGuid();
        var sale = await Created("pos/sales", new
        {
            shiftId = shift, clientReference = "a", payments = new[] { new { methodCode = "CASH", amount = 2648m } },
            lines = new object[]
            {
                new { itemCode = "SODA", description = "Soda, crate", quantity = 2m, unitPrice = 1300m, taxCode = "V16", pack = "crate" },
                new { itemCode = "SODA", description = "Soda", quantity = 1m, unitPrice = 48m, taxCode = "V16" }, // this user may change prices
            },
        });
        Assert.Equal((24m, 58m), (sale.GetProperty("lines")[0].GetProperty("packSize").GetDecimal(), sale.GetProperty("lines")[1].GetProperty("listPrice").GetDecimal()));

        var item = (await Send("maker", HttpMethod.Get, "pos/tills/T1/catalog", null, HttpStatusCode.OK)).GetProperty("items").EnumerateArray().Single(i => i.GetProperty("code").GetString() == "SODA");
        Assert.Equal((51m, 48m, 58m, "Cold drinks"),
            (item.GetProperty("quantity").GetDecimal(), item.GetProperty("lastPrice").GetDecimal(), item.GetProperty("price").GetDecimal(), item.GetProperty("group").GetString()));
        Assert.Equal([348m, 1300m], item.GetProperty("packs").EnumerateArray().Select(p => p.GetProperty("price").GetDecimal()).ToList());
    }
}
