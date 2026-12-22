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
/// AR and AP through the API on PostgreSQL: customers and suppliers, invoices and bills with tax, maker-checker posting,
/// receipts and payments with allocations, aging, and the SQL guards that keep posted documents as they are.
/// </summary>
[Trait("Category", "Integration")]
public sealed class ReceivablesPayablesApiTests(PostgresApiFixture fixture) : IClassFixture<PostgresApiFixture>, IAsyncLifetime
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

    private static async Task<JsonElement> Body(HttpResponseMessage response) => await response.Content.ReadFromJsonAsync<JsonElement>(Json, Ct);

    private static async Task<JsonElement> Expect(HttpResponseMessage response, HttpStatusCode status)
    {
        var text = await response.Content.ReadAsStringAsync(Ct);
        Assert.True(response.StatusCode == status, $"{(int)response.StatusCode} {response.StatusCode}: {text}");
        return text.Length == 0 ? default : JsonDocument.Parse(text).RootElement.Clone();
    }

    private static async Task<string?> ErrorCode(HttpResponseMessage response) =>
        (await Body(response)).TryGetProperty("code", out var c) ? c.GetString() : null;

    /// <summary>Shared setup for every test in the class (one database per class): accounts, KES, VAT 16%, a bank account.</summary>
    public async ValueTask InitializeAsync()
    {
        var m = Maker;
        var accounts = await Body(await m.GetAsync("/api/v1/ledger/accounts", Ct));
        if (accounts.EnumerateArray().Any(a => a.GetProperty("code").GetString() == "1100"))
        {
            return; // another test in this class already set it up
        }

        foreach (var (code, type) in new[] { ("1010", "Asset"), ("1100", "Asset"), ("1300", "Asset"), ("2100", "Liability"), ("2200", "Liability"), ("4000", "Income"), ("5000", "Expense") })
        {
            await Expect(await m.PostAsJsonAsync("/api/v1/ledger/accounts", new { code, name = $"Account {code}", type }, Ct), HttpStatusCode.Created);
        }

        await Expect(await m.PostAsJsonAsync("/api/v1/ledger/currencies", new { code = "KES", name = "Kenya shilling", decimalPlaces = 2, isBase = true }, Ct), HttpStatusCode.Created);
        await Expect(await m.PostAsJsonAsync("/api/v1/ledger/tax-codes", new { code = "V16", name = "VAT 16%", rate = 16m, outputAccountCode = "2200", inputAccountCode = "1300" }, Ct),
            HttpStatusCode.Created);
        await Expect(await Checker.PostAsJsonAsync("/api/v1/ledger/tax-codes/V16/approve", new { remarks = "ok" }, Ct), HttpStatusCode.OK);
        await Expect(await m.PostAsJsonAsync("/api/v1/ledger/bank/accounts", new { code = "BANK1", name = "Main account", bankName = "KCB", accountNumberLast4 = "1234", glAccountCode = "1010" }, Ct),
            HttpStatusCode.Created);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private async Task<List<(string Account, decimal Debit, decimal Credit)>> JournalLines(Guid journalId)
    {
        using var scope = fixture.Factory.Services.CreateScope();
        await using var conn = new NpgsqlConnection(scope.ServiceProvider.GetRequiredService<LedgerDbContext>().Database.GetConnectionString());
        await conn.OpenAsync(Ct);
        await using var cmd = new NpgsqlCommand(
            """
            SELECT a.code, SUM(l.debit), SUM(l.credit) FROM ledger.journal_lines l JOIN ledger.accounts a ON a.id = l.account_id
             WHERE l.journal_entry_id = @id GROUP BY a.code ORDER BY a.code
            """, conn);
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
        var db = scope.ServiceProvider.GetRequiredService<LedgerDbContext>();
        try
        {
            await db.Database.ExecuteSqlRawAsync(sql, Ct);
            return false;
        }
        catch (PostgresException)
        {
            return true;
        }
    }

    [Fact]
    public async Task Invoice_posts_after_a_second_person_approves_and_a_receipt_settles_part_of_it()
    {
        await Expect(await Maker.PostAsJsonAsync("/api/v1/ledger/ar/customers", new
        {
            code = "C1", name = "Acme Ltd", currencyCode = "KES", receivableAccountCode = "1100", paymentTermsDays = 30, creditLimit = 10_000m, taxNumber = "P051234567X",
        }, Ct), HttpStatusCode.Created);

        var invoice = await Expect(await Maker.PostAsJsonAsync("/api/v1/ledger/ar/invoices", new
        {
            customerCode = "C1", invoiceDate = "2026-12-10", reference = "PO-77", description = "Consulting",
            lines = new[] { new { description = "Consulting days", incomeAccountCode = "4000", quantity = 2m, unitPrice = 1_000m, taxCode = "V16" } },
        }, Ct), HttpStatusCode.Created);
        var invoiceId = invoice.GetProperty("id").GetGuid();
        Assert.Equal((2_320m, "2027-01-09"), (invoice.GetProperty("grossTotal").GetDecimal(), invoice.GetProperty("dueDate").GetString()));

        var self = await Maker.PostAsJsonAsync($"/api/v1/ledger/ar/invoices/{invoiceId}/approve", new { remarks = "mine" }, Ct);
        Assert.True(self.StatusCode is HttpStatusCode.UnprocessableEntity or HttpStatusCode.Forbidden or HttpStatusCode.Conflict, $"self-approval gave {self.StatusCode}");

        var posted = await Expect(await Checker.PostAsJsonAsync($"/api/v1/ledger/ar/invoices/{invoiceId}/approve", new { remarks = "ok" }, Ct), HttpStatusCode.OK);
        var journal = posted.GetProperty("journalId").GetGuid();
        Assert.Equal([("1100", 2_320m, 0m), ("2200", 0m, 320m), ("4000", 0m, 2_000m)], await JournalLines(journal));

        // Over the credit limit (10,000 less 2,320 owed): refused.
        var big = await Maker.PostAsJsonAsync("/api/v1/ledger/ar/invoices", new
        {
            customerCode = "C1", invoiceDate = "2026-12-11", description = "Too much",
            lines = new[] { new { description = "Big job", incomeAccountCode = "4000", quantity = 1m, unitPrice = 9_000m, taxCode = (string?)null } },
        }, Ct);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, big.StatusCode);

        var over = await Maker.PostAsJsonAsync("/api/v1/ledger/ar/receipts", new
        {
            customerCode = "C1", receiptDate = "2026-12-20", amount = 3_000m, bankAccountCode = "1010", reference = "MPESA-1",
            allocations = new[] { new { invoiceId, amount = 3_000m } },
        }, Ct);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, over.StatusCode); // more than the invoice owes

        var receipt = await Expect(await Maker.PostAsJsonAsync("/api/v1/ledger/ar/receipts", new
        {
            customerCode = "C1", receiptDate = "2026-12-20", amount = 1_500m, bankAccountCode = "1010", reference = "MPESA-2",
            allocations = new[] { new { invoiceId, amount = 1_500m } },
        }, Ct), HttpStatusCode.Created);
        var receiptPosted = await Expect(await Checker.PostAsJsonAsync($"/api/v1/ledger/ar/receipts/{receipt.GetProperty("id").GetGuid()}/approve", new { remarks = "ok" }, Ct),
            HttpStatusCode.OK);
        Assert.Equal([("1010", 1_500m, 0m), ("1100", 0m, 1_500m)], await JournalLines(receiptPosted.GetProperty("journalId").GetGuid()));

        var after = await Body(await Maker.GetAsync($"/api/v1/ledger/ar/invoices/{invoiceId}", Ct));
        Assert.Equal((1_500m, 820m), (after.GetProperty("amountPaid").GetDecimal(), after.GetProperty("outstanding").GetDecimal()));
        var open = await Body(await Maker.GetAsync("/api/v1/ledger/ar/invoices?customer=C1&openOnly=true", Ct));
        Assert.Single(open.EnumerateArray());

        var aging = await Expect(await Maker.GetAsync("/api/v1/ledger/ar/aging?asOf=2027-02-15", Ct), HttpStatusCode.OK);
        Assert.Contains("820", aging.GetRawText(), StringComparison.Ordinal);

        // The database keeps the posted documents as they are.
        Assert.True(await SqlRefused("UPDATE ledger.ar_invoices SET gross_total = 1 WHERE customer_code = 'C1'"));
        Assert.True(await SqlRefused("UPDATE ledger.ar_invoices SET amount_paid = 0 WHERE customer_code = 'C1'"));
        Assert.True(await SqlRefused("UPDATE ledger.ar_invoice_lines SET unit_price = 1"));
        Assert.True(await SqlRefused("DELETE FROM ledger.ar_invoices WHERE customer_code = 'C1'"));
        Assert.True(await SqlRefused("UPDATE ledger.ar_receipts SET amount = 1 WHERE customer_code = 'C1'"));
        Assert.True(await SqlRefused("DELETE FROM ledger.ar_receipt_allocations"));
        Assert.True(await SqlRefused("UPDATE ledger.customers SET currency_code = 'USD' WHERE code = 'C1'"));
        Assert.True(await SqlRefused("DELETE FROM ledger.customers WHERE code = 'C1'"));
        Assert.False(await SqlRefused("UPDATE ledger.customers SET payment_terms_days = 45 WHERE code = 'C1'")); // terms may change
    }

    [Fact]
    public async Task Bill_posts_with_input_vat_and_a_payment_clears_it()
    {
        await Expect(await Maker.PostAsJsonAsync("/api/v1/ledger/ap/suppliers", new
        {
            code = "S1", name = "Office Supplies Ltd", currencyCode = "KES", payableAccountCode = "2100", paymentTermsDays = 14, taxNumber = "P059876543Y",
        }, Ct), HttpStatusCode.Created);

        var bill = await Expect(await Maker.PostAsJsonAsync("/api/v1/ledger/ap/bills", new
        {
            supplierCode = "S1", supplierInvoiceNumber = "OS-1001", billDate = "2026-12-05", reference = (string?)null, description = "Stationery",
            lines = new[] { new { description = "Paper and toner", expenseAccountCode = "5000", quantity = 1m, unitPrice = 5_000m, taxCode = "V16" } },
        }, Ct), HttpStatusCode.Created);
        var billId = bill.GetProperty("id").GetGuid();
        Assert.Equal(5_800m, bill.GetProperty("grossTotal").GetDecimal());

        var duplicate = await Maker.PostAsJsonAsync("/api/v1/ledger/ap/bills", new
        {
            supplierCode = "S1", supplierInvoiceNumber = "OS-1001", billDate = "2026-12-06", description = "Same invoice again",
            lines = new[] { new { description = "Paper", expenseAccountCode = "5000", quantity = 1m, unitPrice = 10m, taxCode = (string?)null } },
        }, Ct);
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);

        var posted = await Expect(await Checker.PostAsJsonAsync($"/api/v1/ledger/ap/bills/{billId}/approve", new { remarks = "ok" }, Ct), HttpStatusCode.OK);
        Assert.Equal([("1300", 800m, 0m), ("2100", 0m, 5_800m), ("5000", 5_000m, 0m)], await JournalLines(posted.GetProperty("journalId").GetGuid()));

        var payment = await Expect(await Maker.PostAsJsonAsync("/api/v1/ledger/ap/payments", new
        {
            supplierCode = "S1", paymentDate = "2026-12-19", amount = 5_800m, bankAccountCode = "1010", reference = "EFT-9",
            allocations = new[] { new { billId, amount = 5_800m } },
        }, Ct), HttpStatusCode.Created);
        var paid = await Expect(await Checker.PostAsJsonAsync($"/api/v1/ledger/ap/payments/{payment.GetProperty("id").GetGuid()}/approve", new { remarks = "ok" }, Ct), HttpStatusCode.OK);
        Assert.Equal([("1010", 0m, 5_800m), ("2100", 5_800m, 0m)], await JournalLines(paid.GetProperty("journalId").GetGuid()));

        var after = await Body(await Maker.GetAsync($"/api/v1/ledger/ap/bills/{billId}", Ct));
        Assert.Equal(0m, after.GetProperty("outstanding").GetDecimal());
        Assert.Empty((await Body(await Maker.GetAsync("/api/v1/ledger/ap/bills?supplier=S1&openOnly=true", Ct))).EnumerateArray());
        await Expect(await Maker.GetAsync("/api/v1/ledger/ap/aging?asOf=2026-12-31", Ct), HttpStatusCode.OK);

        Assert.True(await SqlRefused("UPDATE ledger.ap_bills SET gross_total = 1 WHERE supplier_code = 'S1'"));
        Assert.True(await SqlRefused("DELETE FROM ledger.ap_bills WHERE supplier_code = 'S1'"));
        Assert.True(await SqlRefused("UPDATE ledger.ap_payments SET amount = 1 WHERE supplier_code = 'S1'"));
        Assert.True(await SqlRefused("DELETE FROM ledger.suppliers WHERE code = 'S1'"));
    }

    [Fact]
    public async Task Rejected_invoice_never_posts_and_unknown_codes_are_refused()
    {
        await Expect(await Maker.PostAsJsonAsync("/api/v1/ledger/ar/customers", new
        {
            code = "C2", name = "Beta Ltd", currencyCode = "KES", receivableAccountCode = "1100", paymentTermsDays = 0, creditLimit = (decimal?)null, taxNumber = (string?)null,
        }, Ct), HttpStatusCode.Created);
        var dup = await Maker.PostAsJsonAsync("/api/v1/ledger/ar/customers", new
        {
            code = "c2", name = "Beta again", currencyCode = "KES", receivableAccountCode = "1100", paymentTermsDays = 0, creditLimit = (decimal?)null, taxNumber = (string?)null,
        }, Ct);
        Assert.Equal(HttpStatusCode.Conflict, dup.StatusCode);

        var badAccount = await Maker.PostAsJsonAsync("/api/v1/ledger/ar/invoices", new
        {
            customerCode = "C2", invoiceDate = "2026-12-10", description = "Wrong account",
            lines = new[] { new { description = "x", incomeAccountCode = "9999", quantity = 1m, unitPrice = 10m, taxCode = (string?)null } },
        }, Ct);
        Assert.True(badAccount.StatusCode is HttpStatusCode.UnprocessableEntity or HttpStatusCode.NotFound or HttpStatusCode.BadRequest, $"unknown account gave {badAccount.StatusCode}");

        var invoice = await Expect(await Maker.PostAsJsonAsync("/api/v1/ledger/ar/invoices", new
        {
            customerCode = "C2", invoiceDate = "2026-12-10", description = "Will be rejected",
            lines = new[] { new { description = "Service", incomeAccountCode = "4000", quantity = 1m, unitPrice = 500m, taxCode = (string?)null } },
        }, Ct), HttpStatusCode.Created);
        var id = invoice.GetProperty("id").GetGuid();
        var rejected = await Expect(await Checker.PostAsJsonAsync($"/api/v1/ledger/ar/invoices/{id}/reject", new { remarks = "wrong price" }, Ct), HttpStatusCode.OK);
        Assert.Equal(JsonValueKind.Null, rejected.GetProperty("journalId").ValueKind);
        var again = await Checker.PostAsJsonAsync($"/api/v1/ledger/ar/invoices/{id}/approve", new { remarks = "ok" }, Ct);
        Assert.NotEqual(HttpStatusCode.OK, again.StatusCode);
        _ = await ErrorCode(again);
    }
}
