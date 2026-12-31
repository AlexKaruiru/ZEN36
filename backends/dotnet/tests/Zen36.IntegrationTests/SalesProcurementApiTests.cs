using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Ledger.Infrastructure;
using Zen36.SharedKernel;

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

    private async Task<JsonElement> Approve(string path, string by = "checker") =>
        await Expect(await As(by).PostAsJsonAsync($"/api/v1/{path}/approve", new { remarks = "ok" }, Ct), HttpStatusCode.OK);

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
        var choices = await Expect(await Maker.GetAsync("/api/v1/proc/choices", Ct), HttpStatusCode.OK);
        Assert.Equal("KES", choices.GetProperty("suppliers")[0].GetProperty("currencyCode").GetString());
        Assert.All(["items", "warehouses", "accounts", "taxCodes"], list => Assert.NotEqual(0, choices.GetProperty(list).GetArrayLength()));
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

        // ---- 5 of the 30 come back: 4 good ones, then a wet one that is credited but not put back.
        var invId = inv.GetProperty("id").GetGuid();
        var dnId = dn.GetProperty("id").GetGuid();
        async Task<HttpResponseMessage> Return(string user, Guid deliveryId, Guid? invoiceId, decimal quantity, bool toStock, string date = "2026-12-14") =>
            await As(user).PostAsJsonAsync("/api/v1/sales/returns", new { deliveryId, invoiceId, date, reason = "Wrong size", lines = new[] { new { lineNo = 1, quantity, toStock } } }, Ct);
        async Task<string?> Code(HttpResponseMessage r) => (await r.Content.ReadFromJsonAsync<JsonElement>(Json, Ct)).GetProperty("code").GetString();

        Assert.Equal("sales.return_needs_invoice", await Code(await Return("maker", dnId, null, 1m, true))); // all of it is invoiced
        Assert.Equal("sales.over_return", await Code(await Return("maker", dnId, invId, 31m, true)));
        Assert.Equal("sales.return_too_early", await Code(await Return("maker", dnId, invId, 1m, true, "2026-12-10")));
        var back = await Expect(await Return("maker", dnId, invId, 4m, true), HttpStatusCode.Created);
        Assert.Equal("sales.return_open", await Code(await Return("maker", dnId, invId, 1m, true)));
        var backPath = $"sales/returns/{back.GetProperty("id").GetGuid()}";
        Assert.Equal("audit.maker_cannot_check", await Code(await Maker.PostAsJsonAsync($"/api/v1/{backPath}/approve", new { remarks = "mine" }, Ct)));
        Assert.Equal((70m, 35_000m), await Stock());
        back = await Approve(backPath);
        Assert.StartsWith("CN-", back.GetProperty("creditNoteNumber").GetString(), StringComparison.Ordinal);
        Assert.StartsWith("SR-", back.GetProperty("stockDocumentNumber").GetString(), StringComparison.Ordinal);
        Assert.Equal((74m, 37_000m), await Stock());
        Assert.Equal((13_000m, 37_000m), (await Balance("5100"), await Balance("1200")));
        Assert.Equal(27_840m, await Balance("1100")); // finance has not approved the credit note yet
        var notePath = $"ledger/ar/credit-notes/{back.GetProperty("creditNoteId").GetGuid()}";
        var note = await Expect(await Checker.GetAsync($"/api/v1/{notePath}", Ct), HttpStatusCode.OK);
        Assert.Equal(("sales", back.GetProperty("number").GetString(), 3_712m), (note.GetProperty("sourceModule").GetString(), note.GetProperty("reference").GetString(), note.GetProperty("grossTotal").GetDecimal()));
        var changed = await Checker.PutAsJsonAsync($"/api/v1/{notePath}", new
        {
            partyCode = "C1", date = "2026-12-14", documentId = (Guid?)null, partyNumber = (string?)null, description = "Other",
            lines = new[] { new { description = "Other", accountCode = "4000", quantity = 1m, unitPrice = 1m, taxCode = (string?)null } },
        }, Ct);
        Assert.False(changed.IsSuccessStatusCode); // it belongs to the return
        Assert.Equal("audit.maker_cannot_check", await Code(await Checker.PostAsJsonAsync($"/api/v1/{notePath}/approve", new { remarks = "ok" }, Ct))); // approved the return
        await Approve(notePath, "finance");
        Assert.Equal((24_128m, -20_800m, -3_328m), (await Balance("1100"), await Balance("4000"), await Balance("2200")));

        var wet = await Expect(await Return("maker", dnId, invId, 1m, false), HttpStatusCode.Created);
        wet = await Approve($"sales/returns/{wet.GetProperty("id").GetGuid()}");
        Assert.Equal(JsonValueKind.Null, wet.GetProperty("stockDocumentNumber").ValueKind);
        await Approve($"ledger/ar/credit-notes/{wet.GetProperty("creditNoteId").GetGuid()}", "finance");
        Assert.Equal(((74m, 37_000m), 23_200m), (await Stock(), await Balance("1100")));
        Assert.Equal("sales.over_return", await Code(await Return("maker", dnId, invId, 26m, true)));

        // ---- Another order: 3 of 10 come back before they are invoiced, so 7 are; one of those comes back while its invoice still waits.
        var so2 = await Expect(await Maker.PostAsJsonAsync("/api/v1/sales/sales-orders", new
        {
            customerCode = "C1", orderDate = "2026-12-14", expectedDate = (string?)null, warehouseCode = "MAIN", reference = (string?)null, notes = (string?)null,
            lines = new[] { new { itemCode = (string?)"PAPER", incomeAccountCode = "4000", description = "A4 paper", quantity = 10m, unitPrice = 800m, taxCode = (string?)null } },
        }, Ct), HttpStatusCode.Created);
        var so2Id = so2.GetProperty("id").GetGuid();
        await Approve($"sales/sales-orders/{so2Id}");
        var dn2 = await Expect(await Maker.PostAsJsonAsync("/api/v1/sales/deliveries", new { orderId = so2Id, date = "2026-12-15", notes = (string?)null, lines = new[] { new { lineNo = 1, quantity = 10m } } }, Ct), HttpStatusCode.Created);
        var dn2Id = dn2.GetProperty("id").GetGuid();
        Assert.Equal("sales.not_delivered", await Code(await Return("maker", dn2Id, null, 1m, true, "2026-12-16")));
        await Approve($"sales/deliveries/{dn2Id}");
        var unbilled = await Approve($"sales/returns/{(await Expect(await Return("maker", dn2Id, null, 3m, true, "2026-12-16"), HttpStatusCode.Created)).GetProperty("id").GetGuid()}");
        Assert.Equal((JsonValueKind.Null, 67m), (unbilled.GetProperty("creditNoteNumber").ValueKind, (await Stock()).Qty));
        var inv2 = await Expect(await Maker.PostAsJsonAsync("/api/v1/sales/sales-invoices", new { orderId = so2Id, invoiceDate = "2026-12-16", lines = new[] { new { lineNo = 1, quantity = 7m } } }, Ct), HttpStatusCode.Created);
        var done = await Expect(await Maker.GetAsync($"/api/v1/sales/sales-orders/{so2Id}", Ct), HttpStatusCode.OK);
        Assert.Equal(("Closed", 3m), (done.GetProperty("state").GetString(), done.GetProperty("lines")[0].GetProperty("returned").GetDecimal()));

        var early2 = await Expect(await Return("maker", dn2Id, inv2.GetProperty("id").GetGuid(), 1m, true, "2026-12-17"), HttpStatusCode.Created);
        var early2Path = $"sales/returns/{early2.GetProperty("id").GetGuid()}";
        early2 = await Approve(early2Path);
        Assert.Contains("INV-", early2.GetProperty("postingError").GetString(), StringComparison.Ordinal); // finance has not approved the invoice
        Assert.Equal(67m, (await Stock()).Qty);
        Assert.Equal("sales.return_posting_failed", await Code(await Checker.PostAsJsonAsync($"/api/v1/{early2Path}/post", new { }, Ct)));
        await Approve($"ledger/ar/invoices/{inv2.GetProperty("arInvoiceId").GetGuid()}");
        early2 = await Expect(await Checker.PostAsJsonAsync($"/api/v1/{early2Path}/post", new { }, Ct), HttpStatusCode.OK);
        Assert.Equal((JsonValueKind.Null, 68m, 34_000m), (early2.GetProperty("postingError").ValueKind, (await Stock()).Qty, (await Stock()).Value));

        // ---- Buying again, 32 at 600: 2 go back before they are invoiced, 2 after. They leave at average cost, the supplier owes what was charged.
        var before = (Grni: await Balance("2150"), Payable: await Balance("2100"), Tax: await Balance("1300"), Adjusted: await Balance("5900"));
        var po2 = await Expect(await Maker.PostAsJsonAsync("/api/v1/proc/purchase-orders", new
        {
            supplierCode = "S1", orderDate = "2026-12-18", expectedDate = (string?)null, warehouseCode = "MAIN", reference = (string?)null, notes = (string?)null,
            lines = new[] { new { itemCode = (string?)"PAPER", expenseAccountCode = (string?)null, description = "A4 paper", quantity = 32m, unitPrice = 600m, taxCode = (string?)"V16" } },
        }, Ct), HttpStatusCode.Created);
        var po2Id = po2.GetProperty("id").GetGuid();
        await Approve($"proc/purchase-orders/{po2Id}");
        var in2 = await Expect(await Maker.PostAsJsonAsync("/api/v1/proc/goods-receipts", new { orderId = po2Id, date = "2026-12-18", notes = (string?)null, lines = new[] { new { lineNo = 1, quantity = 32m } } }, Ct), HttpStatusCode.Created);
        var in2Id = in2.GetProperty("id").GetGuid();
        async Task<HttpResponseMessage> SendBack(Guid? invoiceId, decimal quantity) =>
            await Maker.PostAsJsonAsync("/api/v1/proc/returns", new { receiptId = in2Id, invoiceId, date = "2026-12-19", reason = "Damp", lines = new[] { new { lineNo = 1, quantity } } }, Ct);
        Assert.Equal("proc.not_received", await Code(await SendBack(null, 1m)));
        await Approve($"proc/goods-receipts/{in2Id}");
        Assert.Equal((100m, 53_200m), await Stock());
        var pi2 = await Expect(await Maker.PostAsJsonAsync("/api/v1/proc/supplier-invoices", new
        {
            orderId = po2Id, supplierInvoiceNumber = "PM-900", invoiceDate = "2026-12-19", lines = new[] { new { lineNo = 1, quantity = 30m, unitPrice = 600m } },
        }, Ct), HttpStatusCode.Created);
        Assert.Equal("proc.return_needs_invoice", await Code(await SendBack(null, 3m)));
        var out1 = await Approve($"proc/returns/{(await Expect(await SendBack(null, 2m), HttpStatusCode.Created)).GetProperty("id").GetGuid()}");
        Assert.StartsWith("SI-", out1.GetProperty("stockDocumentNumber").GetString(), StringComparison.Ordinal);
        Assert.Equal((98m, 52_136m), await Stock());
        Assert.Equal(before.Adjusted - 136m, await Balance("5900")); // 2 x (600 - 532)
        var closed = await Expect(await Maker.GetAsync($"/api/v1/proc/purchase-orders/{po2Id}", Ct), HttpStatusCode.OK);
        Assert.Equal(("Closed", 2m), (closed.GetProperty("state").GetString(), closed.GetProperty("lines")[0].GetProperty("returned").GetDecimal()));

        var pi2Id = pi2.GetProperty("id").GetGuid();
        Assert.Equal("proc.over_return", await Code(await SendBack(pi2Id, 31m)));
        var out2 = await Expect(await SendBack(pi2Id, 2m), HttpStatusCode.Created);
        var out2Path = $"proc/returns/{out2.GetProperty("id").GetGuid()}";
        Assert.Equal("audit.maker_cannot_check", await Code(await Maker.PostAsJsonAsync($"/api/v1/{out2Path}/approve", new { remarks = "mine" }, Ct)));
        out2 = await Approve(out2Path);
        Assert.Contains("BILL-", out2.GetProperty("postingError").GetString(), StringComparison.Ordinal); // finance has not approved the bill
        Assert.Equal(98m, (await Stock()).Qty);
        await Approve($"ledger/ap/bills/{pi2.GetProperty("billId").GetGuid()}");
        out2 = await Expect(await Checker.PostAsJsonAsync($"/api/v1/{out2Path}/post", new { }, Ct), HttpStatusCode.OK);
        Assert.Equal((96m, 51_072m), await Stock());
        Assert.StartsWith("DBN-", out2.GetProperty("debitNoteNumber").GetString(), StringComparison.Ordinal);
        await Approve($"ledger/ap/debit-notes/{out2.GetProperty("debitNoteId").GetGuid()}", "finance");
        Assert.Equal(
            (before.Grni, before.Payable - 20_880m + 1_392m, before.Tax + 2_880m - 192m, before.Adjusted - 272m),
            (await Balance("2150"), await Balance("2100"), await Balance("1300"), await Balance("5900")));
        Assert.True(await SqlRefused("UPDATE proc.purchase_returns SET reason = 'x'"));
        Assert.True(await SqlRefused("UPDATE proc.purchase_return_lines SET quantity = 1"));
        Assert.True(await SqlRefused("DELETE FROM proc.purchase_returns"));
        Assert.True(await SqlRefused("UPDATE proc.purchase_order_lines SET returned = 0 WHERE returned > 0"));

        await CreditAndReservedStock();

        // ---- The database keeps these as they are.
        Assert.True(await SqlRefused("UPDATE sales.sales_returns SET reason = 'x'"));
        Assert.True(await SqlRefused("UPDATE sales.sales_return_lines SET quantity = 1"));
        Assert.True(await SqlRefused("DELETE FROM sales.sales_returns"));
        Assert.True(await SqlRefused("UPDATE sales.sales_order_lines SET returned = 0 WHERE returned > 0"));
        Assert.True(await SqlRefused("UPDATE proc.purchase_orders SET supplier_code = 'S2'"));
        Assert.True(await SqlRefused("UPDATE proc.purchase_order_lines SET unit_price = 1"));
        Assert.True(await SqlRefused("UPDATE proc.purchase_order_lines SET received = 0"));
        Assert.True(await SqlRefused("DELETE FROM proc.goods_receipts"));
        Assert.True(await SqlRefused("UPDATE proc.supplier_invoice_lines SET quantity = 1"));
        Assert.True(await SqlRefused("UPDATE sales.sales_orders SET customer_code = 'C2'"));
        Assert.True(await SqlRefused("UPDATE sales.delivery_lines SET quantity = 1"));
        Assert.True(await SqlRefused("DELETE FROM sales.sales_invoices"));
    }

    /// <summary>Who is approved first gets the stock; over the credit limit someone has to allow it, and what went out is billed all the same.</summary>
    private async Task CreditAndReservedStock()
    {
        await Expect(await Maker.PostAsJsonAsync("/api/v1/ledger/ar/customers", new
        {
            code = "C9", name = "Late Payer", currencyCode = "KES", receivableAccountCode = "1100", paymentTermsDays = 0, creditLimit = (decimal?)3000m, taxNumber = (string?)null,
        }, Ct), HttpStatusCode.Created);
        var owed = await Expect(await Maker.PostAsJsonAsync("/api/v1/ledger/ar/invoices", new
        {
            customerCode = "C9", invoiceDate = "2026-12-01", reference = (string?)null, description = "Old debt",
            lines = new[] { new { description = "Work", incomeAccountCode = "4000", quantity = 1m, unitPrice = 500m, taxCode = (string?)null } },
        }, Ct), HttpStatusCode.Created);
        await Approve($"ledger/ar/invoices/{owed.GetProperty("id").GetGuid()}");

        async Task<Guid> Order(string? item, decimal quantity, decimal price, bool approve = true)
        {
            var made = await Expect(await Maker.PostAsJsonAsync("/api/v1/sales/sales-orders", new
            {
                customerCode = "C9", orderDate = "2026-12-21", warehouseCode = item is null ? null : "MAIN",
                lines = new[] { new { itemCode = item, incomeAccountCode = "4000", description = "Something", quantity, unitPrice = price, taxCode = (string?)null } },
            }, Ct), HttpStatusCode.Created);
            var id = made.GetProperty("id").GetGuid();
            return approve ? (await Approve($"sales/sales-orders/{id}")).GetProperty("id").GetGuid() : id;
        }

        async Task<JsonElement> Checks(Guid id) => await Expect(await Maker.GetAsync($"/api/v1/sales/sales-orders/{id}/checks", Ct), HttpStatusCode.OK);
        async Task<Guid> Deliver(Guid id, decimal quantity) => (await Expect(await Maker.PostAsJsonAsync("/api/v1/sales/deliveries",
            new { orderId = id, date = "2026-12-21", lines = new[] { new { lineNo = 1, quantity } } }, Ct), HttpStatusCode.Created)).GetProperty("id").GetGuid();

        Assert.Equal(96m, (await Stock()).Qty);
        var first = await Order("PAPER", 94m, 1m);
        var second = await Order("PAPER", 5m, 1m);
        var stock = (await Checks(second)).GetProperty("stock")[0];
        Assert.Equal([5m, 96m, 94m, 2m, 3m], new[] { "needed", "onHand", "reserved", "free", "missing" }.Select(f => stock.GetProperty(f).GetDecimal()));
        var balance = await Expect(await Maker.GetAsync("/api/v1/inv/balances?itemCode=PAPER", Ct), HttpStatusCode.OK);
        Assert.Equal(99m, balance[0].GetProperty("reserved").GetDecimal());
        var waiting = $"sales/deliveries/{await Deliver(second, 5m)}";
        Assert.Equal("PAPER: 96 in stock, but 94 is reserved for orders approved earlier.", (await Approve(waiting)).GetProperty("postingError").GetString());
        await Expect(await Maker.PostAsJsonAsync($"/api/v1/sales/sales-orders/{first}/close", new { }, Ct), HttpStatusCode.OK);
        await Expect(await Checker.PostAsJsonAsync($"/api/v1/{waiting}/post", new { }, Ct), HttpStatusCode.OK);
        Assert.Equal(91m, (await Stock()).Qty);

        var big = await Order(null, 1m, 3000m, approve: false);
        var credit = (await Checks(big)).GetProperty("credit");
        Assert.Equal([3000m, 500m, 5m, 3000m, 3505m, 500m], new[] { "limit", "owes", "otherOrders", "thisOrder", "wouldOwe", "overdue" }.Select(f => credit.GetProperty(f).GetDecimal()));
        Assert.Equal(BusinessTime.DayOf(DateTimeOffset.UtcNow).DayNumber - new DateOnly(2026, 12, 1).DayNumber, credit.GetProperty("daysLate").GetInt32());
        async Task<string?> Refused(object body)
        {
            var r = await Checker.PostAsJsonAsync($"/api/v1/sales/sales-orders/{big}/approve", body, Ct);
            return (await r.Content.ReadFromJsonAsync<JsonElement>(Json, Ct)).GetProperty("code").GetString();
        }

        Assert.Equal("sales.credit_stopped", await Refused(new { remarks = "ok" }));
        Assert.Equal("sales.credit_reason_required", await Refused(new { allowOverCredit = true }));
        var allowed = await Expect(await Checker.PostAsJsonAsync($"/api/v1/sales/sales-orders/{big}/approve", new { allowOverCredit = true, remarks = "Pays on Friday" }, Ct), HttpStatusCode.OK);
        Assert.Equal("Would owe 3,505.00, at most 3,000.00 is allowed.", allowed.GetProperty("creditException").GetString());
        Assert.True(await SqlRefused("UPDATE sales.sales_orders SET credit_exception = NULL WHERE credit_exception IS NOT NULL"));
        await Approve($"sales/deliveries/{await Deliver(big, 1m)}");
        await Expect(await Maker.PostAsJsonAsync("/api/v1/sales/sales-invoices", new { orderId = big, invoiceDate = "2026-12-22", lines = new[] { new { lineNo = 1, quantity = 1m } } }, Ct), HttpStatusCode.Created);
    }

    [Fact]
    public async Task Price_list_to_quote_to_order()
    {
        await SetUpAsync();
        var m = Maker;
        await Expect(await m.PostAsJsonAsync("/api/v1/sales/price-lists", new { code = "RETAIL", name = "Retail", currencyCode = "KES", isDefault = true }, Ct), HttpStatusCode.Created);
        await Expect(await m.PostAsJsonAsync("/api/v1/sales/price-lists", new { code = "TRADE", name = "Trade", currencyCode = "KES", isDefault = true }, Ct), HttpStatusCode.Created);
        await Expect(await m.PutAsJsonAsync("/api/v1/sales/price-lists/RETAIL", new { name = "Retail", isDefault = true, isActive = true }, Ct), HttpStatusCode.OK); // takes the default back
        await Expect(await m.PutAsJsonAsync("/api/v1/inv/items/PAPER/selling", new { taxCode = "V16" }, Ct), HttpStatusCode.OK);
        var choices = await Expect(await m.GetAsync("/api/v1/sales/choices", Ct), HttpStatusCode.OK);
        Assert.Equal("V16", choices.GetProperty("items").EnumerateArray().Single(i => i.GetProperty("code").GetString() == "PAPER").GetProperty("taxCode").GetString());
        Assert.Equal(("KES", "KES"), (choices.GetProperty("baseCurrencyCode").GetString(), choices.GetProperty("customers")[0].GetProperty("currencyCode").GetString()));
        Assert.All(["items", "warehouses", "incomeAccounts", "taxCodes"], list => Assert.NotEqual(0, choices.GetProperty(list).GetArrayLength()));
        var prices = await Expect(await m.PostAsJsonAsync("/api/v1/sales/price-lists/RETAIL/prices", new
        {
            prices = new[]
            {
                new { itemCode = "PAPER", minQuantity = 0m, effectiveFrom = "2026-12-01", unitPrice = 800m },
                new { itemCode = "PAPER", minQuantity = 20m, effectiveFrom = "2026-12-01", unitPrice = 760m },
                new { itemCode = "PAPER", minQuantity = 100m, effectiveFrom = "2026-12-01", unitPrice = 1m },
            },
        }, Ct), HttpStatusCode.OK);
        var wrong = prices.GetProperty("prices")[2].GetProperty("id").GetGuid();
        await Expect(await m.DeleteAsync($"/api/v1/sales/price-lists/RETAIL/prices/{wrong}", Ct), HttpStatusCode.OK);
        await Expect(await m.PutAsJsonAsync("/api/v1/sales/customer-terms/C1", new { priceListCode = (string?)null, discountPercent = 5m }, Ct), HttpStatusCode.OK);
        var proposed = await Expect(await m.GetAsync("/api/v1/sales/prices?customerCode=C1&date=2026-12-10", Ct), HttpStatusCode.OK);
        Assert.Equal(("RETAIL", 5m, 2), (proposed.GetProperty("priceListCode").GetString(), proposed.GetProperty("discountPercent").GetDecimal(), proposed.GetProperty("prices").GetArrayLength()));

        var day = BusinessTime.DayOf(DateTimeOffset.UtcNow);
        object Lines(decimal discount) => new[] { new { itemCode = "PAPER", incomeAccountCode = "4000", description = "A4 paper", quantity = 20m, unitPrice = 760m, taxCode = "V16", discountPercent = discount } };
        var quote = await Expect(await m.PostAsJsonAsync("/api/v1/sales/quotes", new { customerCode = "C1", quoteDate = day, validUntil = day.AddDays(7), lines = Lines(50m) }, Ct), HttpStatusCode.Created);
        var path = $"sales/quotes/{quote.GetProperty("id").GetGuid()}";
        var corrected = await Expect(await m.PutAsJsonAsync($"/api/v1/{path}", new { customerCode = "C1", quoteDate = day, validUntil = day.AddDays(7), lines = Lines(10m) }, Ct), HttpStatusCode.OK);
        Assert.Equal((13_680m, 2_188.80m), (corrected.GetProperty("netTotal").GetDecimal(), corrected.GetProperty("taxTotal").GetDecimal()));
        Assert.Equal(722m, corrected.GetProperty("lines")[0].GetProperty("agreedPrice").GetDecimal()); // 760 less 5%
        await Approve(path);
        Assert.True(await SqlRefused("UPDATE sales.sales_quotes SET net_total = 1"));
        Assert.True(await SqlRefused("DELETE FROM sales.sales_quote_lines"));

        object Order() => new { customerCode = "C1", orderDate = day, warehouseCode = "MAIN", quoteId = quote.GetProperty("id").GetGuid(), lines = Lines(10m) };
        var order = await Expect(await m.PostAsJsonAsync("/api/v1/sales/sales-orders", Order(), Ct), HttpStatusCode.Created);
        Assert.Equal(684m, order.GetProperty("lines")[0].GetProperty("unitPrice").GetDecimal());
        Assert.NotEqual(HttpStatusCode.Created, (await m.PostAsJsonAsync("/api/v1/sales/sales-orders", Order(), Ct)).StatusCode); // once
        Assert.True(await SqlRefused("UPDATE sales.sales_order_lines SET discount_percent = 0 WHERE discount_percent = 10"));

        await Expect(await Checker.PostAsJsonAsync($"/api/v1/sales/sales-orders/{order.GetProperty("id").GetGuid()}/reject", new { remarks = "Too low" }, Ct), HttpStatusCode.OK);
        Assert.Equal("Open", (await Expect(await m.GetAsync($"/api/v1/{path}", Ct), HttpStatusCode.OK)).GetProperty("outcome").GetString());
        await Expect(await m.PostAsJsonAsync($"/api/v1/{path}/extend", new { validUntil = day.AddDays(30) }, Ct), HttpStatusCode.OK);
        await Expect(await m.PostAsJsonAsync($"/api/v1/{path}/decline", new { reason = "Bought elsewhere" }, Ct), HttpStatusCode.OK);
        Assert.True(await SqlRefused("UPDATE sales.sales_quotes SET outcome = 'Open', decline_reason = NULL"));

        var offer = await Expect(await m.PostAsJsonAsync("/api/v1/inv/offers", new
        {
            name = "Paper week", kind = "PercentOff", value = 10m, firstDay = day, lastDay = day.AddDays(7), items = new[] { "PAPER" },
        }, Ct), HttpStatusCode.Created);
        await Approve($"inv/offers/{offer.GetProperty("id").GetGuid()}");
        proposed = await Expect(await m.GetAsync($"/api/v1/sales/prices?customerCode=C1&date={day:yyyy-MM-dd}", Ct), HttpStatusCode.OK);
        Assert.Equal("Paper week", proposed.GetProperty("offers")[0].GetProperty("name").GetString());
        var sold = await Expect(await m.PostAsJsonAsync("/api/v1/sales/sales-orders", new { customerCode = "C1", orderDate = day, warehouseCode = "MAIN", withOffers = true, lines = Lines(5m) }, Ct), HttpStatusCode.Created);
        var line = sold.GetProperty("lines")[0];
        Assert.Equal((722m, 649.8m, "OFF-000001"), (line.GetProperty("agreedPrice").GetDecimal(), line.GetProperty("unitPrice").GetDecimal(), line.GetProperty("offerCode").GetString()));
        Assert.True(await SqlRefused("UPDATE sales.sales_order_lines SET offer_code = NULL, offer_name = NULL WHERE offer_code IS NOT NULL"));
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
