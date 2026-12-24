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
/// Buy and sell a stock item through the API on PostgreSQL: purchase order → goods receipt (stock in, Dr inventory / Cr GRNI)
/// → supplier invoice (an AP bill clearing GRNI); sales order → delivery (stock out at average cost, Dr cost of sales / Cr inventory)
/// → sales invoice (an AR invoice). Checks quantities, journals, over-receipt / over-delivery refusals and the SQL guards.
/// </summary>
[Trait("Category", "Integration")]
public sealed class SalesProcurementApiTests(PostgresApiFixture fixture) : IClassFixture<PostgresApiFixture>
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
        if (accounts.EnumerateArray().Any(a => a.GetProperty("code").GetString() == "2150"))
        {
            return;
        }

        foreach (var (code, type) in new[] { ("1100", "Asset"), ("1200", "Asset"), ("1300", "Asset"), ("2100", "Liability"), ("2150", "Liability"), ("2200", "Liability"),
                     ("4000", "Income"), ("5100", "Expense"), ("5200", "Expense"), ("5900", "Expense") })
        {
            await Expect(await m.PostAsJsonAsync("/api/v1/ledger/accounts", new { code, name = $"Account {code}", type }, Ct), HttpStatusCode.Created);
        }

        await Expect(await m.PostAsJsonAsync("/api/v1/ledger/currencies", new { code = "KES", name = "Kenya shilling", decimalPlaces = 2, isBase = true }, Ct), HttpStatusCode.Created);
        await Expect(await m.PostAsJsonAsync("/api/v1/ledger/tax-codes", new { code = "V16", name = "VAT 16%", rate = 16m, outputAccountCode = "2200", inputAccountCode = "1300" }, Ct),
            HttpStatusCode.Created);
        await Approve("ledger/tax-codes/V16");
        await Expect(await m.PostAsJsonAsync("/api/v1/ledger/ap/suppliers", new
        {
            code = "S1", name = "Paper Mills Ltd", currencyCode = "KES", payableAccountCode = "2100", paymentTermsDays = 30, taxNumber = (string?)null,
        }, Ct), HttpStatusCode.Created);
        await Expect(await m.PostAsJsonAsync("/api/v1/ledger/ar/customers", new
        {
            code = "C1", name = "City School", currencyCode = "KES", receivableAccountCode = "1100", paymentTermsDays = 30, creditLimit = (decimal?)null, taxNumber = (string?)null,
        }, Ct), HttpStatusCode.Created);
        await Expect(await m.PostAsJsonAsync("/api/v1/inv/warehouses", new { code = "MAIN", name = "Main store" }, Ct), HttpStatusCode.Created);
        await Expect(await m.PostAsJsonAsync("/api/v1/inv/items", new
        {
            code = "PAPER", name = "A4 paper ream", unit = "ream", inventoryAccountCode = "1200", adjustmentAccountCode = "5900", reorderLevel = (decimal?)10m,
        }, Ct), HttpStatusCode.Created);
    }

    private async Task<List<(string Account, decimal Debit, decimal Credit)>> Lines(string whereJournal)
    {
        using var scope = fixture.Factory.Services.CreateScope();
        await using var conn = new NpgsqlConnection(scope.ServiceProvider.GetRequiredService<LedgerDbContext>().Database.GetConnectionString());
        await conn.OpenAsync(Ct);
        await using var cmd = new NpgsqlCommand(
            $"SELECT l.account_code, SUM(l.debit), SUM(l.credit) FROM ledger.journal_lines l JOIN ledger.journal_entries j ON j.id = l.journal_entry_id WHERE {whereJournal} GROUP BY l.account_code ORDER BY l.account_code",
            conn);
        var rows = new List<(string, decimal, decimal)>();
        await using var reader = await cmd.ExecuteReaderAsync(Ct);
        while (await reader.ReadAsync(Ct))
        {
            rows.Add((reader.GetString(0), reader.GetDecimal(1), reader.GetDecimal(2)));
        }

        return rows;
    }

    private async Task<decimal> Balance(string account)
    {
        var rows = await Lines("true");
        return rows.Where(r => r.Account == account).Sum(r => r.Debit - r.Credit);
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

    private async Task<(decimal Qty, decimal Value)> Stock()
    {
        var rows = await Expect(await Maker.GetAsync("/api/v1/inv/balances?itemCode=PAPER&warehouseCode=MAIN&includeZero=true", Ct), HttpStatusCode.OK);
        var row = rows.EnumerateArray().Single();
        return (row.GetProperty("quantity").GetDecimal(), row.GetProperty("value").GetDecimal());
    }

    [Fact]
    public async Task Buy_then_sell_a_stock_item_end_to_end()
    {
        await SetUpAsync();

        // ---- Buy 100 reams at 500, received in two parts.
        var po = await Expect(await Maker.PostAsJsonAsync("/api/v1/proc/purchase-orders", new
        {
            supplierCode = "S1", orderDate = "2026-12-01", expectedDate = "2026-12-05", warehouseCode = "MAIN", reference = "REQ-1", notes = (string?)null,
            lines = new[] { new { itemCode = (string?)"PAPER", expenseAccountCode = (string?)null, description = "A4 paper", quantity = 100m, unitPrice = 500m, taxCode = (string?)"V16" } },
        }, Ct), HttpStatusCode.Created);
        var poId = po.GetProperty("id").GetGuid();
        Assert.Equal(50_000m, po.GetProperty("netTotal").GetDecimal());
        var early = await Maker.PostAsJsonAsync("/api/v1/proc/goods-receipts", new { orderId = poId, date = "2026-12-02", notes = (string?)null, lines = new[] { new { lineNo = 1, quantity = 10m } } }, Ct);
        Assert.NotEqual(HttpStatusCode.Created, early.StatusCode); // order not approved yet
        Assert.NotEqual(HttpStatusCode.OK, (await Maker.PostAsJsonAsync($"/api/v1/proc/purchase-orders/{poId}/approve", new { remarks = "mine" }, Ct)).StatusCode);
        await Approve($"proc/purchase-orders/{poId}");

        var grn1 = await Expect(await Maker.PostAsJsonAsync("/api/v1/proc/goods-receipts", new
        {
            orderId = poId, date = "2026-12-04", notes = "First lot", lines = new[] { new { lineNo = 1, quantity = 60m } },
        }, Ct), HttpStatusCode.Created);
        var posted1 = await Approve($"proc/goods-receipts/{grn1.GetProperty("id").GetGuid()}");
        Assert.True(posted1.GetProperty("postedAt").ValueKind != JsonValueKind.Null, posted1.GetRawText());
        Assert.Equal((60m, 30_000m), await Stock());

        var tooMany = await Maker.PostAsJsonAsync("/api/v1/proc/goods-receipts", new { orderId = poId, date = "2026-12-05", notes = (string?)null, lines = new[] { new { lineNo = 1, quantity = 41m } } }, Ct);
        Assert.NotEqual(HttpStatusCode.Created, tooMany.StatusCode); // 60 + 41 > 100
        var grn2 = await Expect(await Maker.PostAsJsonAsync("/api/v1/proc/goods-receipts", new
        {
            orderId = poId, date = "2026-12-05", notes = "Rest", lines = new[] { new { lineNo = 1, quantity = 40m } },
        }, Ct), HttpStatusCode.Created);
        await Approve($"proc/goods-receipts/{grn2.GetProperty("id").GetGuid()}");
        Assert.Equal((100m, 50_000m), await Stock());
        Assert.Equal((50_000m, -50_000m), (await Balance("1200"), await Balance("2150")));

        // Supplier invoice → AP bill (Dr GRNI 50,000 + input VAT 8,000 / Cr payables 58,000) once the bill is approved.
        var si = await Expect(await Maker.PostAsJsonAsync("/api/v1/proc/supplier-invoices", new
        {
            orderId = poId, supplierInvoiceNumber = "PM-889", invoiceDate = "2026-12-06", lines = new[] { new { lineNo = 1, quantity = 100m, unitPrice = 500m } },
        }, Ct), HttpStatusCode.Created);
        Assert.Equal(58_000m, si.GetProperty("grossTotal").GetDecimal());
        var bill = await Approve($"ledger/ap/bills/{si.GetProperty("billId").GetGuid()}");
        Assert.Equal(0m, await Balance("2150")); // GRNI cleared
        Assert.Equal([("1300", 8_000m, 0m), ("2100", 0m, 58_000m), ("2150", 50_000m, 0m)], await Lines($"j.id = '{bill.GetProperty("journalId").GetGuid()}'"));
        Assert.NotEqual(HttpStatusCode.Created, (await Maker.PostAsJsonAsync("/api/v1/proc/supplier-invoices", new
        {
            orderId = poId, supplierInvoiceNumber = "PM-890", invoiceDate = "2026-12-06", lines = new[] { new { lineNo = 1, quantity = 1m, unitPrice = 500m } },
        }, Ct)).StatusCode); // everything received is already invoiced
        var order = await Expect(await Maker.GetAsync($"/api/v1/proc/purchase-orders/{poId}", Ct), HttpStatusCode.OK);
        var line = order.GetProperty("lines")[0];
        Assert.Equal((100m, 100m), (line.GetProperty("received").GetDecimal(), line.GetProperty("invoiced").GetDecimal()));

        // ---- Sell 30 reams at 800.
        var so = await Expect(await Maker.PostAsJsonAsync("/api/v1/sales/sales-orders", new
        {
            customerCode = "C1", orderDate = "2026-12-10", expectedDate = (string?)null, warehouseCode = "MAIN", reference = "LPO-5", notes = (string?)null,
            lines = new[] { new { itemCode = (string?)"PAPER", incomeAccountCode = "4000", description = "A4 paper", quantity = 30m, unitPrice = 800m, taxCode = (string?)"V16" } },
        }, Ct), HttpStatusCode.Created);
        var soId = so.GetProperty("id").GetGuid();
        Assert.StartsWith("SO-", so.GetProperty("number").GetString(), StringComparison.Ordinal);
        Assert.Equal("maker", so.GetProperty("createdBy").GetString());
        await Approve($"sales/sales-orders/{soId}");
        var overDeliver = await Maker.PostAsJsonAsync("/api/v1/sales/deliveries", new { orderId = soId, date = "2026-12-11", notes = (string?)null, lines = new[] { new { lineNo = 1, quantity = 31m } } }, Ct);
        Assert.NotEqual(HttpStatusCode.Created, overDeliver.StatusCode);
        var dn = await Expect(await Maker.PostAsJsonAsync("/api/v1/sales/deliveries", new
        {
            orderId = soId, date = "2026-12-11", notes = "Delivered by van", lines = new[] { new { lineNo = 1, quantity = 30m } },
        }, Ct), HttpStatusCode.Created);
        var delivered = await Approve($"sales/deliveries/{dn.GetProperty("id").GetGuid()}");
        Assert.True(delivered.GetProperty("postedAt").ValueKind != JsonValueKind.Null, delivered.GetRawText());
        Assert.Equal((70m, 35_000m), await Stock());
        Assert.Equal((15_000m, 35_000m), (await Balance("5100"), await Balance("1200")));

        var inv = await Expect(await Maker.PostAsJsonAsync("/api/v1/sales/sales-invoices", new
        {
            orderId = soId, invoiceDate = "2026-12-11", lines = new[] { new { lineNo = 1, quantity = 30m } },
        }, Ct), HttpStatusCode.Created);
        Assert.Equal(27_840m, inv.GetProperty("grossTotal").GetDecimal());
        await Approve($"ledger/ar/invoices/{inv.GetProperty("arInvoiceId").GetGuid()}");
        Assert.Equal((27_840m, -24_000m, -3_840m), (await Balance("1100"), await Balance("4000"), await Balance("2200")));
        Assert.NotEqual(HttpStatusCode.Created, (await Maker.PostAsJsonAsync("/api/v1/sales/sales-invoices", new
        {
            orderId = soId, invoiceDate = "2026-12-12", lines = new[] { new { lineNo = 1, quantity = 1m } },
        }, Ct)).StatusCode); // can't invoice more than delivered

        // ---- The database keeps these as they are.
        Assert.True(await SqlRefused("UPDATE proc.purchase_orders SET supplier_code = 'S2'"));
        Assert.True(await SqlRefused("UPDATE proc.purchase_order_lines SET unit_price = 1"));
        Assert.True(await SqlRefused("UPDATE proc.purchase_order_lines SET received = 0"));
        Assert.True(await SqlRefused("DELETE FROM proc.goods_receipts"));
        Assert.True(await SqlRefused("UPDATE proc.supplier_invoice_lines SET quantity = 1"));
        Assert.True(await SqlRefused("UPDATE sales.sales_orders SET customer_code = 'C2'"));
        Assert.True(await SqlRefused("UPDATE sales.delivery_lines SET quantity = 1"));
        Assert.True(await SqlRefused("DELETE FROM sales.sales_invoices"));
    }

    [Fact]
    public async Task Service_purchase_without_stock_and_cancelled_orders()
    {
        await SetUpAsync();
        var po = await Expect(await Maker.PostAsJsonAsync("/api/v1/proc/purchase-orders", new
        {
            supplierCode = "S1", orderDate = "2026-12-01", expectedDate = (string?)null, warehouseCode = (string?)null, reference = (string?)null, notes = "Cleaning",
            lines = new[] { new { itemCode = (string?)null, expenseAccountCode = (string?)"5200", description = "Office cleaning December", quantity = 1m, unitPrice = 12_000m, taxCode = (string?)null } },
        }, Ct), HttpStatusCode.Created);
        var poId = po.GetProperty("id").GetGuid();
        await Approve($"proc/purchase-orders/{poId}");
        var grn = await Expect(await Maker.PostAsJsonAsync("/api/v1/proc/goods-receipts", new
        {
            orderId = poId, date = "2026-12-31", notes = "Service done", lines = new[] { new { lineNo = 1, quantity = 1m } },
        }, Ct), HttpStatusCode.Created);
        var posted = await Approve($"proc/goods-receipts/{grn.GetProperty("id").GetGuid()}");
        Assert.Equal(JsonValueKind.Null, posted.GetProperty("stockDocumentNumber").ValueKind); // no stock moved
        var si = await Expect(await Maker.PostAsJsonAsync("/api/v1/proc/supplier-invoices", new
        {
            orderId = poId, supplierInvoiceNumber = "CL-12", invoiceDate = "2026-12-31", lines = new[] { new { lineNo = 1, quantity = 1m, unitPrice = 12_000m } },
        }, Ct), HttpStatusCode.Created);
        var bill = await Approve($"ledger/ap/bills/{si.GetProperty("billId").GetGuid()}");
        Assert.Contains(("5200", 12_000m, 0m), await Lines($"j.id = '{bill.GetProperty("journalId").GetGuid()}'"));

        var badAccount = await Maker.PostAsJsonAsync("/api/v1/proc/purchase-orders", new
        {
            supplierCode = "S1", orderDate = "2026-12-01", expectedDate = (string?)null, warehouseCode = (string?)null, reference = (string?)null, notes = (string?)null,
            lines = new[] { new { itemCode = (string?)null, expenseAccountCode = (string?)"2100", description = "Wrong type", quantity = 1m, unitPrice = 1m, taxCode = (string?)null } },
        }, Ct);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, badAccount.StatusCode); // a liability is not an expense account

        var so = await Expect(await Maker.PostAsJsonAsync("/api/v1/sales/sales-orders", new
        {
            customerCode = "C1", orderDate = "2026-12-10", expectedDate = (string?)null, warehouseCode = (string?)null, reference = (string?)null, notes = (string?)null,
            lines = new[] { new { itemCode = (string?)null, incomeAccountCode = "4000", description = "Training day", quantity = 1m, unitPrice = 20_000m, taxCode = (string?)null } },
        }, Ct), HttpStatusCode.Created);
        var soId = so.GetProperty("id").GetGuid();
        await Approve($"sales/sales-orders/{soId}");
        var cancelled = await Expect(await Maker.PostAsJsonAsync($"/api/v1/sales/sales-orders/{soId}/cancel", new { remarks = "Customer withdrew" }, Ct), HttpStatusCode.OK);
        Assert.Equal("Cancelled", cancelled.GetProperty("state").GetString());
        Assert.NotEqual(HttpStatusCode.Created, (await Maker.PostAsJsonAsync("/api/v1/sales/deliveries", new
        {
            orderId = soId, date = "2026-12-11", notes = (string?)null, lines = new[] { new { lineNo = 1, quantity = 1m } },
        }, Ct)).StatusCode);
    }
}
