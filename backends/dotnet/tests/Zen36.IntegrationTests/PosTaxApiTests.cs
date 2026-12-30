using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Ledger.Contracts;
using Zen36.Modules.Ledger.Infrastructure;
using Zen36.SharedKernel;

namespace Zen36.IntegrationTests;

/// <summary>
/// Point of sale and tax compliance through the API on PostgreSQL: a till shift with tax-inclusive sales, offline resend,
/// void, cash-up with a shortage and the shift journal; a VAT return built from posted AR/AP documents and a withholding
/// certificate, filed and paid, a manual return, the eTIMS queue; and the SQL guards.
/// </summary>
[Trait("Category", "Integration")]
public sealed class PosTaxApiTests(PostgresApiFixture fixture) : IClassFixture<PostgresApiFixture>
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

    private static async Task<JsonElement> Expect(HttpResponseMessage response, params HttpStatusCode[] status)
    {
        var text = await response.Content.ReadAsStringAsync(Ct);
        Assert.True(status.Contains(response.StatusCode), $"{(int)response.StatusCode} {response.StatusCode}: {text}");
        return text.Length == 0 ? default : JsonDocument.Parse(text).RootElement.Clone();
    }

    private async Task<JsonElement> Approve(string path) =>
        await Expect(await Checker.PostAsJsonAsync($"/api/v1/{path}/approve", new { remarks = "ok" }, Ct), HttpStatusCode.OK);

    private async Task SetUpAsync()
    {
        var m = Maker;
        var accounts = await Expect(await m.GetAsync("/api/v1/ledger/accounts", Ct), HttpStatusCode.OK);
        if (accounts.EnumerateArray().Any(a => a.GetProperty("code").GetString() == "4500"))
        {
            return;
        }

        foreach (var (code, type) in new[] { ("1010", "Asset"), ("1030", "Asset"), ("1100", "Asset"), ("1200", "Asset"), ("1300", "Asset"), ("2100", "Liability"), ("2200", "Liability"),
                     ("3000", "Equity"), ("4000", "Income"), ("4500", "Income"), ("5000", "Expense"), ("5100", "Expense"), ("5800", "Expense"), ("5900", "Expense") })
        {
            await Expect(await m.PostAsJsonAsync("/api/v1/ledger/accounts", new { code, name = $"Account {code}", type }, Ct), HttpStatusCode.Created);
        }

        await Expect(await m.PostAsJsonAsync("/api/v1/ledger/currencies", new { code = "KES", name = "Kenya shilling", decimalPlaces = 2, isBase = true }, Ct), HttpStatusCode.Created);
        await Expect(await m.PostAsJsonAsync("/api/v1/ledger/tax-codes", new { code = "V16", name = "VAT 16%", rate = 16m, outputAccountCode = "2200", inputAccountCode = "1300" }, Ct),
            HttpStatusCode.Created);
        await Approve("ledger/tax-codes/V16");
    }

    private async Task<List<(string Account, decimal Debit, decimal Credit)>> JournalByNumber(long number)
    {
        using var scope = fixture.Factory.Services.CreateScope();
        await using var conn = new NpgsqlConnection(scope.ServiceProvider.GetRequiredService<LedgerDbContext>().Database.GetConnectionString());
        await conn.OpenAsync(Ct);
        await using var cmd = new NpgsqlCommand(
            """
            SELECT l.account_code, SUM(l.debit), SUM(l.credit) FROM ledger.journal_lines l JOIN ledger.journal_entries j ON j.id = l.journal_entry_id
             WHERE j.number = @n GROUP BY l.account_code ORDER BY l.account_code
            """, conn);
        cmd.Parameters.AddWithValue("n", number);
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

    private object Sale(Guid shiftId, string reference, decimal qty, string method, decimal paid) => new
    {
        shiftId, clientReference = reference, soldAt = (DateTimeOffset?)null, customerName = (string?)null,
        lines = new[] { new { itemCode = "SODA", description = "Soda 500ml", quantity = qty, unitPrice = 116m, taxCode = (string?)"V16" } },
        payments = new[] { new { methodCode = method, amount = paid, reference = (string?)null } },
    };

    [Fact]
    public async Task Till_shift_sells_voids_cashes_up_and_posts()
    {
        await SetUpAsync();
        var m = Maker;
        await Expect(await m.PostAsJsonAsync("/api/v1/inv/warehouses", new { code = "SHOP", name = "Shop floor" }, Ct), HttpStatusCode.Created);
        await Expect(await m.PostAsJsonAsync("/api/v1/inv/items", new
        {
            code = "SODA", name = "Soda 500ml", unit = "btl", inventoryAccountCode = "1200", adjustmentAccountCode = "5900", reorderLevel = (decimal?)null,
        }, Ct), HttpStatusCode.Created);
        var stock = await Expect(await m.PostAsJsonAsync("/api/v1/inv/stock-documents", new
        {
            kind = "Receipt", date = "2026-12-01", warehouseCode = "SHOP", toWarehouseCode = (string?)null, contraAccountCode = (string?)"3000", reference = "OPEN", notes = (string?)null,
            lines = new[] { new { itemCode = "SODA", quantity = 10m, unitCost = (decimal?)60m } },
        }, Ct), HttpStatusCode.Created);
        await Approve($"inv/stock-documents/{stock.GetProperty("id").GetGuid()}");

        await Expect(await m.PostAsJsonAsync("/api/v1/pos/payment-methods", new { code = "CASH", name = "Cash", kind = "Cash", accountCode = (string?)null }, Ct), HttpStatusCode.Created, HttpStatusCode.OK);
        await Expect(await m.PostAsJsonAsync("/api/v1/pos/payment-methods", new { code = "MPESA", name = "M-Pesa", kind = "Mobile", accountCode = (string?)"1030" }, Ct), HttpStatusCode.Created, HttpStatusCode.OK);
        await Expect(await m.PostAsJsonAsync("/api/v1/pos/tills", new { code = "T1", name = "Till 1", warehouseCode = "SHOP", cashAccountCode = "1010" }, Ct), HttpStatusCode.Created, HttpStatusCode.OK);

        var shift = await Expect(await m.PostAsJsonAsync("/api/v1/pos/shifts", new { tillCode = "T1", cashier = "cashier.one", openingFloat = 1_000m }, Ct), HttpStatusCode.Created);
        var shiftId = shift.GetProperty("id").GetGuid();
        Assert.False((await m.PostAsJsonAsync("/api/v1/pos/shifts", new { tillCode = "T1", cashier = "cashier.two", openingFloat = 0m }, Ct)).IsSuccessStatusCode); // one open shift per till

        var s1 = await Expect(await m.PostAsJsonAsync("/api/v1/pos/sales", Sale(shiftId, "T1-0001", 2m, "CASH", 300m), Ct), HttpStatusCode.Created);
        Assert.Equal((232m, 68m), (s1.GetProperty("total").GetDecimal(), s1.GetProperty("change").GetDecimal()));
        Assert.Equal((200m, 32m), (s1.GetProperty("lines")[0].GetProperty("net").GetDecimal(), s1.GetProperty("lines")[0].GetProperty("tax").GetDecimal()));
        var resent = await Expect(await m.PostAsJsonAsync("/api/v1/pos/sales", Sale(shiftId, "T1-0001", 2m, "CASH", 300m), Ct), HttpStatusCode.Created, HttpStatusCode.OK);
        Assert.Equal(s1.GetProperty("id").GetGuid(), resent.GetProperty("id").GetGuid()); // offline resend: same sale, not a second one
        Assert.False((await m.PostAsJsonAsync("/api/v1/pos/sales", Sale(shiftId, "T1-0002", 1m, "MPESA", 100m), Ct)).IsSuccessStatusCode); // underpaid

        var s2 = await Expect(await m.PostAsJsonAsync("/api/v1/pos/sales", Sale(shiftId, "T1-0002", 1m, "MPESA", 116m), Ct), HttpStatusCode.Created);
        await Expect(await m.PostAsJsonAsync($"/api/v1/pos/sales/{s2.GetProperty("id").GetGuid()}/void", new { reason = "Wrong item" }, Ct), HttpStatusCode.OK);
        await Expect(await m.PostAsJsonAsync("/api/v1/pos/sales", Sale(shiftId, "T1-0003", 1m, "MPESA", 116m), Ct), HttpStatusCode.Created);

        var catalog = await Expect(await m.GetAsync("/api/v1/pos/tills/T1/catalog", Ct), HttpStatusCode.OK);
        var soda = catalog.GetProperty("items").EnumerateArray().Single(i => i.GetProperty("code").GetString() == "SODA");
        Assert.Equal((7m, 116m, "V16"), (soda.GetProperty("quantity").GetDecimal(), soda.GetProperty("lastPrice").GetDecimal(), soda.GetProperty("lastTaxCode").GetString())); // 10 less 3 sold, void not counted
        Assert.Contains(catalog.GetProperty("taxCodes").EnumerateArray(), t => t.GetProperty("code").GetString() == "V16");

        var closed = await Expect(await m.PostAsJsonAsync($"/api/v1/pos/shifts/{shiftId}/close", new { countedCash = 1_230m, note = "2 short" }, Ct), HttpStatusCode.OK);
        Assert.Equal((2, 1, 348m, 48m, 1_232m, -2m), (closed.GetProperty("salesCount").GetInt32(), closed.GetProperty("voidedCount").GetInt32(),
            closed.GetProperty("grossSales").GetDecimal(), closed.GetProperty("taxTotal").GetDecimal(), closed.GetProperty("expectedCash").GetDecimal(),
            closed.GetProperty("variance").GetDecimal()));
        Assert.True(closed.GetProperty("posted").GetBoolean(), closed.GetRawText());
        var journal = await JournalByNumber(closed.GetProperty("journalNumber").GetInt64());
        Assert.Contains(("4500", 0m, 300m), journal);
        Assert.Contains(("2200", 0m, 48m), journal);
        Assert.Contains(("1030", 116m, 0m), journal);
        Assert.Contains(("5800", 2m, 0m), journal);
        var balance = (await Expect(await m.GetAsync("/api/v1/inv/balances?itemCode=SODA&warehouseCode=SHOP", Ct), HttpStatusCode.OK))[0];
        catalog = await Expect(await m.GetAsync("/api/v1/pos/tills/T1/catalog", Ct), HttpStatusCode.OK);
        Assert.Equal(7m, catalog.GetProperty("items")[0].GetProperty("quantity").GetDecimal()); // issued now: not counted twice
        Assert.Equal((7m, 420m), (balance.GetProperty("quantity").GetDecimal(), balance.GetProperty("value").GetDecimal())); // 3 sold, the voided one back

        Assert.False((await m.PostAsJsonAsync("/api/v1/pos/sales", Sale(shiftId, "T1-0004", 1m, "CASH", 116m), Ct)).IsSuccessStatusCode); // shift closed

        // Both receipts of the shift, not the voided one, are in the tax register that the VAT return and eTIMS read.
        using (var scope = fixture.Factory.Services.CreateScope())
        {
            var today = BusinessTime.DayOf(DateTimeOffset.UtcNow);
            var receipts = (await scope.ServiceProvider.GetRequiredService<ITaxRegister>().ListAsync(today.AddDays(-1), today, Ct)).Where(d => d.Number.StartsWith("RCPT-")).ToList();
            Assert.Equal((2, 300m, 48m), (receipts.Count, receipts.Sum(d => d.Net), receipts.Sum(d => d.Tax)));
            Assert.All(receipts, d => Assert.Equal(("KES", 16m, TaxDocumentKind.Sale), (d.CurrencyCode, d.Lines[0].TaxRate, d.Kind)));
        }

        Assert.True(await SqlRefused($"UPDATE pos.shifts SET counted_cash = 1232 WHERE id = '{shiftId}'"));
        Assert.True(await SqlRefused("UPDATE pos.sales SET status = 'Completed' WHERE client_reference = 'T1-0002'"));
        Assert.True(await SqlRefused("UPDATE pos.sale_lines SET quantity = 1"));
        Assert.True(await SqlRefused("DELETE FROM pos.sale_payments"));
    }

    [Fact]
    public async Task Vat_return_is_built_from_the_books_filed_and_paid()
    {
        await SetUpAsync();
        var m = Maker;
        await Expect(await m.PostAsJsonAsync("/api/v1/ledger/ar/customers", new
        {
            code = "C1", name = "County Hospital", currencyCode = "KES", receivableAccountCode = "1100", paymentTermsDays = 30, creditLimit = (decimal?)null, taxNumber = "P051111111A",
        }, Ct), HttpStatusCode.Created);
        await Expect(await m.PostAsJsonAsync("/api/v1/ledger/ap/suppliers", new
        {
            code = "S1", name = "Wholesaler", currencyCode = "KES", payableAccountCode = "2100", paymentTermsDays = 30, taxNumber = "P052222222B",
        }, Ct), HttpStatusCode.Created);
        var invoice = await Expect(await m.PostAsJsonAsync("/api/v1/ledger/ar/invoices", new
        {
            customerCode = "C1", invoiceDate = "2026-11-10", reference = (string?)null, description = "Supplies",
            lines = new[] { new { description = "Supplies", incomeAccountCode = "4000", quantity = 1m, unitPrice = 100_000m, taxCode = (string?)"V16" } },
        }, Ct), HttpStatusCode.Created);
        await Approve($"ledger/ar/invoices/{invoice.GetProperty("id").GetGuid()}");
        var bill = await Expect(await m.PostAsJsonAsync("/api/v1/ledger/ap/bills", new
        {
            supplierCode = "S1", supplierInvoiceNumber = "W-1", billDate = "2026-11-12", reference = (string?)null, description = "Stock",
            lines = new[] { new { description = "Stock", expenseAccountCode = "5000", quantity = 1m, unitPrice = 50_000m, taxCode = (string?)"V16" } },
        }, Ct), HttpStatusCode.Created);
        await Approve($"ledger/ap/bills/{bill.GetProperty("id").GetGuid()}");
        await Expect(await m.PostAsJsonAsync("/api/v1/tax/certificates", new
        {
            direction = "Received", kind = "Vat", certificateNo = "WHV-0001", date = "2026-11-25", partyPin = "P051111111A", partyName = "County Hospital",
            invoiceNumber = (string?)invoice.GetProperty("number").GetString(), grossAmount = 116_000m, taxWithheld = 2_000m,
        }, Ct), HttpStatusCode.Created, HttpStatusCode.OK);

        await Expect(await m.PostAsJsonAsync("/api/v1/tax/obligations", new { code = "VAT", name = "VAT return", kind = "Vat", dueDay = 20 }, Ct), HttpStatusCode.Created, HttpStatusCode.OK);
        await Expect(await m.PostAsJsonAsync("/api/v1/tax/obligations", new { code = "PAYE", name = "PAYE", kind = "Manual", dueDay = 9 }, Ct), HttpStatusCode.Created, HttpStatusCode.OK);
        Assert.False((await m.PostAsJsonAsync("/api/v1/tax/returns", new { obligationCode = "VAT", year = 2026, month = 12 }, Ct)).IsSuccessStatusCode); // month not over yet

        var vat = await Expect(await m.PostAsJsonAsync("/api/v1/tax/returns", new { obligationCode = "VAT", year = 2026, month = 11 }, Ct), HttpStatusCode.Created, HttpStatusCode.OK);
        Assert.Equal((100_000m, 16_000m, 50_000m, 8_000m, 2_000m, 6_000m), (vat.GetProperty("taxableSales").GetDecimal(), vat.GetProperty("outputTax").GetDecimal(),
            vat.GetProperty("taxablePurchases").GetDecimal(), vat.GetProperty("inputTax").GetDecimal(), vat.GetProperty("withholdingCredits").GetDecimal(),
            vat.GetProperty("payable").GetDecimal()));
        Assert.False((await m.PostAsJsonAsync("/api/v1/tax/returns/VAT/2026/11/pay", new { paymentReference = "PRN-1", paidOn = "2026-12-15" }, Ct)).IsSuccessStatusCode); // not filed
        await Expect(await m.PostAsJsonAsync("/api/v1/tax/returns/VAT/2026/11/file", new { acknowledgementNo = "KRA-ACK-1" }, Ct), HttpStatusCode.OK);
        var paid = await Expect(await m.PostAsJsonAsync("/api/v1/tax/returns/VAT/2026/11/pay", new { paymentReference = "PRN-1", paidOn = "2026-12-15" }, Ct), HttpStatusCode.OK);
        Assert.Equal("Paid", paid.GetProperty("status").GetString());

        var paye = await Expect(await m.PostAsJsonAsync("/api/v1/tax/returns", new { obligationCode = "PAYE", year = 2026, month = 11, amount = (decimal?)45_000m }, Ct),
            HttpStatusCode.Created, HttpStatusCode.OK);
        Assert.Equal(45_000m, paye.GetProperty("payable").GetDecimal());
        var calendar = await Expect(await m.GetAsync("/api/v1/tax/calendar?year=2026", Ct), HttpStatusCode.OK);
        Assert.Contains(calendar.EnumerateArray(), c => c.GetProperty("obligationCode").GetString() == "VAT" && c.GetProperty("status").GetString() == "Paid");

        await Expect(await m.GetAsync("/api/v1/tax/calendar", Ct), HttpStatusCode.OK); // no year = this year (was a 500)
        Assert.Equal(HttpStatusCode.BadRequest, (await m.GetAsync("/api/v1/tax/calendar?year=99999", Ct)).StatusCode);

        var queued = await Expect(await m.PostAsJsonAsync("/api/v1/tax/etims/queue", new { from = "2026-11-01", to = "2026-11-30" }, Ct), HttpStatusCode.OK);
        Assert.Equal(1, queued.GetProperty("queued").GetInt32());
        Assert.Equal(1, (await Expect(await m.PostAsJsonAsync("/api/v1/tax/etims/queue", new { from = "2026-11-01", to = "2026-11-30" }, Ct), HttpStatusCode.OK))
            .GetProperty("alreadyQueued").GetInt32());

        var wrong = new { direction = "Received", kind = "IncomeTax", certificateNo = "WHT-0009", date = "2026-11-26", partyPin = "P051111111A", partyName = "County Hospital", grossAmount = 1_000m, taxWithheld = 500m };
        var entered = await Expect(await m.PostAsJsonAsync("/api/v1/tax/certificates", wrong, Ct), HttpStatusCode.Created);
        Assert.Equal(HttpStatusCode.Conflict, (await m.PostAsJsonAsync("/api/v1/tax/certificates", wrong, Ct)).StatusCode);
        await Expect(await m.PostAsJsonAsync($"/api/v1/tax/certificates/{entered.GetProperty("id").GetGuid()}/void", new { reason = "Wrong amount" }, Ct), HttpStatusCode.OK);
        await Expect(await m.PostAsJsonAsync("/api/v1/tax/certificates", wrong with { taxWithheld = 50m }, Ct), HttpStatusCode.Created); // the number is free again
        Assert.Equal(3, (await Expect(await m.GetAsync("/api/v1/tax/certificates?year=2026", Ct), HttpStatusCode.OK)).GetArrayLength());
        Assert.Equal(2, (await Expect(await m.GetAsync("/api/v1/tax/returns?year=2026", Ct), HttpStatusCode.OK)).GetArrayLength());
        Assert.Equal(2, (await Expect(await m.GetAsync("/api/v1/tax/returns/VAT/2026/11/documents", Ct), HttpStatusCode.OK)).GetArrayLength());
        Assert.False((await Expect(await m.GetAsync("/api/v1/tax/returns/VAT/2026/11", Ct), HttpStatusCode.OK)).GetProperty("changed").GetBoolean());
        await Expect(await m.GetAsync("/api/v1/tax/etims/setup", Ct), HttpStatusCode.OK);
        await Expect(await m.PostAsync("/api/v1/tax/etims/retry", null, Ct), HttpStatusCode.OK);

        Assert.True(await SqlRefused("UPDATE tax.returns SET payable = 1 WHERE obligation_code = 'VAT'"));
        Assert.True(await SqlRefused("UPDATE tax.withholding_certificates SET tax_withheld = 1"));
        Assert.True(await SqlRefused("DELETE FROM tax.etims_documents"));
        Assert.True(await SqlRefused("UPDATE tax.obligations SET kind = 'Manual' WHERE code = 'VAT'"));
    }
}
