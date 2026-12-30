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
/// Goods ordered in dollars: stock comes in at the rate of each receipt, the bills clear exactly that, and the difference to the rate of the bill
/// is an exchange loss. What goes back leaves nothing behind either.
/// </summary>
[Trait("Category", "Integration")]
public sealed class ForeignOrderApiTests(PostgresApiFixture fixture) : IClassFixture<PostgresApiFixture>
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

    [Fact]
    public async Task Goods_bought_in_dollars_come_in_at_the_rate_of_the_day_and_the_bills_clear_them()
    {
        foreach (var (code, type) in new[] { ("1200", "Asset"), ("2100", "Liability"), ("2150", "Liability"), ("5900", "Expense"), ("7000", "Expense") })
        {
            await Made("ledger/accounts", new { code, name = $"Account {code}", type });
        }

        await Made("ledger/currencies", new { code = "KES", name = "Kenya shilling", decimalPlaces = 2, isBase = true });
        await Made("ledger/currencies", new { code = "USD", name = "US dollar", decimalPlaces = 2, isBase = false });
        foreach (var (rateDate, rate) in new[] { ("2026-12-01", 130m), ("2026-12-10", 132m) })
        {
            await Approve($"ledger/exchange-rates/{(await Made("ledger/exchange-rates", new { currencyCode = "USD", rateDate, rate })).GetProperty("id")}");
        }

        await Made("ledger/ap/suppliers", new { code = "USDCO", name = "Dollar Co", currencyCode = "USD", payableAccountCode = "2100", paymentTermsDays = 30 });
        await Made("inv/warehouses", new { code = "MAIN", name = "Main store" });
        await Made("inv/items", new { code = "PAPER", name = "Paper", unit = "ream", inventoryAccountCode = "1200", adjustmentAccountCode = "5900" });
        var order = await Made("proc/purchase-orders", new
        {
            supplierCode = "USDCO", orderDate = "2026-11-20", warehouseCode = "MAIN", lines = new[] { new { itemCode = "PAPER", description = "Paper", quantity = 100m, unitPrice = 10m } },
        });
        var orderId = order.GetProperty("id").GetGuid();
        await Approve($"proc/purchase-orders/{orderId}");

        object Receipt(string date, decimal quantity) => new { orderId, date, lines = new[] { new { lineNo = 1, quantity } } };
        await Refused("proc/goods-receipts", Receipt("2026-11-25", 60m), HttpStatusCode.UnprocessableEntity, "ledger.rate_missing");
        var first = await Approve($"proc/goods-receipts/{(await Made("proc/goods-receipts", Receipt("2026-12-05", 60m))).GetProperty("id")}");
        Assert.Equal((130m, "2026-12-01"), (first.GetProperty("exchangeRate").GetDecimal(), first.GetProperty("rateDate").GetString()));
        Assert.Equal((10m, 1300m), (first.GetProperty("lines")[0].GetProperty("unitPrice").GetDecimal(), first.GetProperty("lines")[0].GetProperty("unitCost").GetDecimal()));
        Assert.Equal(["1200 78000 0", "2150 0 78000"], await JournalAsync(first.GetProperty("stockDocumentNumber").GetString()!));
        await Approve($"proc/goods-receipts/{(await Made("proc/goods-receipts", Receipt("2026-12-12", 40m))).GetProperty("id")}");
        Assert.Equal("2150 130800 0", await UnbilledAsync());

        // Freight is shared over what the goods cost in shillings.
        var receiptId = first.GetProperty("id").GetGuid();
        var shares = await Expect(await Maker.PostAsJsonAsync("/api/v1/proc/landed-costs/preview", new
        {
            receiptIds = new[] { receiptId }, date = "2026-12-12", costs = new[] { new { description = "Freight", amount = 600m, basis = "Value" } },
        }, Ct), HttpStatusCode.OK);
        Assert.Equal((1300m, 1310m), (shares[0].GetProperty("unitCost").GetDecimal(), shares[0].GetProperty("landedUnitCost").GetDecimal()));

        // Ten go back before the bill, five after it.
        object Return(string date, decimal quantity, Guid? invoiceId) => new { receiptId, invoiceId, date, reason = "Damaged", lines = new[] { new { lineNo = 1, quantity } } };
        await Approve($"proc/returns/{(await Made("proc/returns", Return("2026-12-13", 10m, null))).GetProperty("id")}");
        Assert.Equal("2150 130800 13000", await UnbilledAsync());

        var invoiceId = Guid.Empty;
        foreach (var number in new[] { "D-1", "D-2" })
        {
            var invoice = await Made("proc/supplier-invoices", new
            {
                orderId, supplierInvoiceNumber = number, invoiceDate = "2026-12-14", lines = new[] { new { lineNo = 1, quantity = 45m, unitPrice = 10m } },
            });
            invoiceId = invoice.GetProperty("id").GetGuid();
            var bill = await Approve($"ledger/ap/bills/{invoice.GetProperty("billId")}");
            Assert.Equal(["2100 0 59400", "2150 58900 0", "7000 500 0"], await JournalAsync(bill.GetProperty("number").GetString()!)); // 450 dollars at 132
        }

        Assert.Equal("2150 130800 130800", await UnbilledAsync());

        var back = await Approve($"proc/returns/{(await Made("proc/returns", Return("2026-12-15", 5m, invoiceId))).GetProperty("id")}");
        Assert.Equal(JsonValueKind.Null, back.GetProperty("postingError").ValueKind);
        await Approve($"ledger/ap/debit-notes/{back.GetProperty("debitNoteId")}", "boss"); // the checker made it, by approving the return
        Assert.Equal(["2100 6600 0", "2150 0 6500", "7000 0 100"], await JournalAsync(back.GetProperty("debitNoteNumber").GetString()!));
        Assert.Equal("2150 137300 137300", await UnbilledAsync());
    }

    private async Task<List<string>> JournalAsync(string reference) => await RowsAsync(
        "SELECT l.account_code, l.debit, l.credit FROM ledger.journal_lines l JOIN ledger.journal_entries j ON j.id = l.journal_entry_id WHERE j.reference = $1 ORDER BY 1", reference);

    /// <summary>What is received and not billed: a credit.</summary>
    private async Task<string> UnbilledAsync() => (await RowsAsync(
        "SELECT account_code, sum(credit), sum(debit) FROM ledger.journal_lines WHERE account_code = $1 GROUP BY 1", "2150")).Single();

    private async Task<List<string>> RowsAsync(string sql, string parameter)
    {
        using var scope = fixture.Factory.Services.CreateScope();
        await using var conn = new NpgsqlConnection(scope.ServiceProvider.GetRequiredService<LedgerDbContext>().Database.GetConnectionString());
        await conn.OpenAsync(Ct);
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue(parameter);
        var rows = new List<string>();
        await using var reader = await cmd.ExecuteReaderAsync(Ct);
        while (await reader.ReadAsync(Ct))
        {
            rows.Add(FormattableString.Invariant($"{reader.GetString(0)} {reader.GetDecimal(1):0.##} {reader.GetDecimal(2):0.##}"));
        }

        return rows;
    }
}
