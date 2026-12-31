using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Zen36.Infrastructure.Common.Security;

namespace Zen36.IntegrationTests;

/// <summary>
/// The file of an import: two orders in one container, papers that come in, free days at the port, goods received from it, freight and duty added,
/// and what each item really cost. Closed when all of it is finished.
/// </summary>
[Trait("Category", "Integration")]
public sealed class ShipmentApiTests(PostgresApiFixture fixture) : IClassFixture<PostgresApiFixture>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private HttpClient Maker => As("maker");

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

    private async Task<JsonElement> Put(string path, object body, HttpStatusCode status = HttpStatusCode.OK) =>
        await Expect(await Maker.PutAsJsonAsync($"/api/v1/{path}", body, Ct), status);

    [Fact]
    public async Task A_container_from_order_to_landed_cost()
    {
        foreach (var (code, type) in new[] { ("1200", "Asset"), ("2100", "Liability"), ("2150", "Liability"), ("5900", "Expense") })
        {
            await Made("ledger/accounts", new { code, name = $"Account {code}", type });
        }

        await Made("ledger/currencies", new { code = "KES", name = "Kenya shilling", decimalPlaces = 2, isBase = true });
        await Made("inv/warehouses", new { code = "MAIN", name = "Main store" });
        foreach (var (item, supplier) in new[] { ("TV", "S1"), ("CABLE", "S2") })
        {
            await Made("ledger/ap/suppliers", new { code = supplier, name = $"Supplier {supplier}", currencyCode = "KES", payableAccountCode = "2100", paymentTermsDays = 30 });
            await Made("inv/items", new { code = item, name = item, unit = "pcs", inventoryAccountCode = "1200", adjustmentAccountCode = "5900" });
        }

        var tv = await Order("S1", "TV", 10m, 30_000m);
        var cable = await Order("S2", "CABLE", 100m, 200m);
        object File(Guid[] orderIds, int? revision = null, string? arrivedOn = null, string? freeUntil = null, string? clearedOn = null, bool landed = false) => new
        {
            orderIds, revision, mode = "Sea", carrier = "Maersk Tema", transportNumber = "BL-778", containers = "MSKU1234567", port = "Mombasa", agent = "Bahari Clearing",
            departedOn = "2026-11-02", expectedOn = "2026-11-28", arrivedOn, freeUntil, clearedOn,
            papers = new object[] { new { kind = "Bill of lading", number = "BL-778", receivedOn = "2026-11-10" }, new { kind = "Certificate of conformity", receivedOn = landed ? "2026-11-30" : null } },
            costs = new object[] { new { description = "Sea freight", amount = 20_000m, basis = "Value" }, new { description = "Import duty", amount = 30_000m, basis = "Value" } },
        };

        // One order that waits for approval is not on its way yet.
        await Refused("proc/shipments", File([tv]), HttpStatusCode.UnprocessableEntity, "proc.order_not_open");
        await Approve($"proc/purchase-orders/{tv}");
        await Approve($"proc/purchase-orders/{cable}");
        var file = await Made("proc/shipments", File([tv]));
        var path = $"proc/shipments/{file.GetProperty("id")}";
        Assert.Equal(("SHP-000001", "OnTheWay", 50_000m, 0m), (Text(file, "number"), Text(file, "state"), Number(file, "expectedCosts"), Number(file, "actualCosts")));
        Assert.Equal(1, (await List()).GetProperty("papersMissing").GetInt32());

        // Goods of an order that is not on it cannot come with it.
        await Refused("proc/goods-receipts", Receipt(cable, 100m), HttpStatusCode.UnprocessableEntity, "proc.order_not_on_shipment");
        var changed = await Put(path, File([tv, cable], file.GetProperty("revision").GetInt32(), "2026-11-30", "2026-12-06"));
        Assert.Equal(("Arrived", 2), (Text(changed, "state"), changed.GetProperty("orders").GetArrayLength()));
        await Put(path, File([tv], file.GetProperty("revision").GetInt32()), HttpStatusCode.Conflict); // somebody else changed it since

        object Receipt(Guid orderId, decimal quantity) => new
        {
            orderId, date = "2026-12-04", shipmentId = file.GetProperty("id").GetGuid(), lines = new[] { new { lineNo = 1, quantity } },
        };
        var first = await Made("proc/goods-receipts", Receipt(tv, 10m));
        Assert.Equal("SHP-000001", Text(first, "shipmentNumber"));
        await Refused($"{path}/close", new { }, HttpStatusCode.UnprocessableEntity, "proc.shipment_unfinished");
        await Approve($"proc/goods-receipts/{first.GetProperty("id")}");
        var second = await Made("proc/goods-receipts", Receipt(cable, 100m));
        await Approve($"proc/goods-receipts/{second.GetProperty("id")}");
        await Put(path, File([cable]), HttpStatusCode.UnprocessableEntity); // the sets came with it

        // Goods that came some other way do not share the costs of this container.
        var more = await Order("S1", "TV", 1m, 30_000m);
        await Approve($"proc/purchase-orders/{more}");
        var other = await Made("proc/goods-receipts", new { orderId = more, date = "2026-12-04", lines = new[] { new { lineNo = 1, quantity = 1m } } });
        await Approve($"proc/goods-receipts/{other.GetProperty("id")}");
        object Costs(params JsonElement[] receipts) => new
        {
            receiptIds = receipts.Select(r => r.GetProperty("id").GetGuid()), date = "2026-12-08", reference = "BL-778",
            costs = new[] { new { description = "Sea freight", amount = 21_000m, basis = "Value" }, new { description = "Import duty", amount = 32_000m, basis = "Value" } },
        };
        await Refused("proc/landed-costs", Costs(first, other), HttpStatusCode.UnprocessableEntity, "proc.landed_cost_one_shipment");
        var landed = await Made("proc/landed-costs", Costs(first, second));
        await Refused($"{path}/close", new { }, HttpStatusCode.UnprocessableEntity, "proc.shipment_unfinished");
        await Approve($"proc/landed-costs/{landed.GetProperty("id")}");

        // 320,000 of goods bore 53,000: 16.5625 for every hundred.
        var done = await Put(path, File([tv, cable], null, "2026-11-30", "2026-12-06", "2026-12-03", landed: true));
        Assert.Equal(("Cleared", 50_000m, 53_000m), (Text(done, "state"), Number(done, "expectedCosts"), Number(done, "actualCosts")));
        Assert.Equal(["CABLE 100 20000 3312.5 200 233.125", "TV 10 300000 49687.5 30000 34968.75"], done.GetProperty("items").EnumerateArray().Select(i =>
            FormattableString.Invariant($"{Text(i, "itemCode")} {Number(i, "quantity"):0.##} {Number(i, "value"):0.##} {Number(i, "share"):0.##} {Number(i, "unitCost"):0.####} {Number(i, "landedUnitCost"):0.####}")));
        Assert.Equal(["GRN-000001", "GRN-000002"], done.GetProperty("receipts").EnumerateArray().Select(r => Text(r, "receiptNumber")));
        Assert.Equal("LC-000001", Text(done.GetProperty("landedCosts").EnumerateArray().Single(), "number"));

        // Closed: nothing changes until it is opened again, such as for a late bill.
        Assert.Equal("Closed", Text(await Expect(await Maker.PostAsync($"/api/v1/{path}/close", null, Ct), HttpStatusCode.OK), "state"));
        await Put(path, File([tv, cable]), HttpStatusCode.Conflict);
        await Refused("proc/landed-costs", Costs(first, second), HttpStatusCode.Conflict, "proc.shipment_closed");
        Assert.Equal("Cleared", Text(await Expect(await Maker.PostAsync($"/api/v1/{path}/reopen", null, Ct), HttpStatusCode.OK), "state"));

        async Task<Guid> Order(string supplierCode, string itemCode, decimal quantity, decimal unitPrice) => (await Made("proc/purchase-orders", new
        {
            supplierCode, orderDate = "2026-11-01", warehouseCode = "MAIN", lines = new[] { new { itemCode, description = itemCode, quantity, unitPrice } },
        })).GetProperty("id").GetGuid();

        async Task<JsonElement> List() => (await Expect(await Maker.GetAsync("/api/v1/proc/shipments", Ct), HttpStatusCode.OK)).EnumerateArray().Single();
    }

    private static string? Text(JsonElement e, string name) => e.GetProperty(name).GetString();

    private static decimal Number(JsonElement e, string name) => e.GetProperty(name).GetDecimal();
}
