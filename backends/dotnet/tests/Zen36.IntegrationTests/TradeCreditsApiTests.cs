using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Ledger.Contracts;
using Zen36.Modules.Ledger.Infrastructure;

namespace Zen36.IntegrationTests;

/// <summary>
/// Credit notes, debit notes, leftover credit and refunds on PostgreSQL. After every story the customers' and suppliers' account in the
/// ledger must equal what the documents say is owed, less the credit that is left: the check at the end of each test.
/// </summary>
[Trait("Category", "Integration")]
public sealed class TradeCreditsApiTests(PostgresApiFixture fixture) : IClassFixture<PostgresApiFixture>, IAsyncLifetime
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<(HttpStatusCode Status, JsonElement Body)> Call(string user, HttpMethod method, string path, object? body)
    {
        using var client = fixture.Factory.CreateClient();
        client.DefaultRequestHeaders.Add(HttpCurrentUser.DevUserHeader, user);
        using var request = new HttpRequestMessage(method, "/api/v1/" + path) { Content = body is null ? null : JsonContent.Create(body) };
        var response = await client.SendAsync(request, Ct);
        var text = await response.Content.ReadAsStringAsync(Ct);
        return (response.StatusCode, text.Length == 0 ? default : JsonDocument.Parse(text).RootElement.Clone());
    }

    private async Task<JsonElement> Do(string user, HttpMethod method, string path, object? body = null)
    {
        var (status, result) = await Call(user, method, path, body);
        Assert.True((int)status < 300, $"{user} {method} {path}: {(int)status} {result}");
        return result;
    }

    private Task<JsonElement> Get(string path) => Do("maker", HttpMethod.Get, path);

    private async Task<string?> Refused(string user, string path, object body)
    {
        var (status, result) = await Call(user, HttpMethod.Post, path, body);
        Assert.True((int)status is >= 400 and < 500, $"{path}: {(int)status} {result}");
        return result.GetProperty("code").GetString();
    }

    /// <summary>Entered by one person, approved by another.</summary>
    private async Task<JsonElement> Posted(string path, object body)
    {
        var entered = await Do("maker", HttpMethod.Post, path, body);
        Assert.Equal("Pending", entered.GetProperty("status").GetString());
        var posted = await Do("checker", HttpMethod.Post, $"{path}/{Id(entered)}/approve", new { remarks = "ok" });
        Assert.NotNull(posted.GetProperty("journalId").GetString());
        return posted;
    }

    private static Guid Id(JsonElement e) => e.GetProperty("id").GetGuid();

    private static decimal Amount(JsonElement e, string name) => e.GetProperty(name).GetDecimal();

    private async Task<T> Sql<T>(string sql, Func<NpgsqlDataReader, Task<T>> read)
    {
        using var scope = fixture.Factory.Services.CreateScope();
        await using var connection = new NpgsqlConnection(scope.ServiceProvider.GetRequiredService<LedgerDbContext>().Database.GetConnectionString());
        await connection.OpenAsync(Ct);
        await using var command = new NpgsqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync(Ct);
        return await read(reader);
    }

    private Task<List<string>> Journal(JsonElement record) => Sql(
        $"""
        SELECT a.code || ' ' || trim_scale(l.debit) || ' ' || trim_scale(l.credit) FROM ledger.journal_lines l JOIN ledger.accounts a ON a.id = l.account_id
         WHERE l.journal_entry_id = '{record.GetProperty("journalId").GetString()}' ORDER BY a.code
        """, async r =>
        {
            var lines = new List<string>();
            while (await r.ReadAsync(Ct))
            {
                lines.Add(r.GetString(0));
            }

            return lines;
        });

    private Task<decimal> Scalar(string sql) => Sql(sql, async r => await r.ReadAsync(Ct) && !await r.IsDBNullAsync(0, Ct) ? r.GetDecimal(0) : 0);

    private async Task<bool> SqlRefused(string sql)
    {
        try
        {
            await Sql(sql, _ => Task.FromResult(0));
            return false;
        }
        catch (PostgresException)
        {
            return true;
        }
    }

    public async ValueTask InitializeAsync()
    {
        if (await Scalar("SELECT count(*)::numeric FROM ledger.accounts WHERE code = '7000'") > 0)
        {
            return;
        }

        foreach (var (code, type) in new[] { ("1010", "Asset"), ("1100", "Asset"), ("1110", "Asset"), ("1300", "Asset"), ("2100", "Liability"), ("2110", "Liability"), ("2200", "Liability"),
                     ("4000", "Income"), ("5000", "Expense"), ("7000", "Income") })
        {
            await Do("maker", HttpMethod.Post, "ledger/accounts", new { code, name = $"Account {code}", type });
        }

        await Do("maker", HttpMethod.Post, "ledger/currencies", new { code = "KES", name = "Kenya shilling", decimalPlaces = 2, isBase = true });
        await Do("maker", HttpMethod.Post, "ledger/currencies", new { code = "USD", name = "US dollar", decimalPlaces = 2, isBase = false });
        await Do("maker", HttpMethod.Post, "ledger/tax-codes", new { code = "V16", name = "VAT 16%", rate = 16m, outputAccountCode = "2200", inputAccountCode = "1300" });
        await Do("checker", HttpMethod.Post, "ledger/tax-codes/V16/approve", new { remarks = "ok" });
        foreach (var (rateDate, rate) in new[] { ("2026-12-01", 100m), ("2026-12-10", 110m), ("2026-12-20", 120m) })
        {
            var entered = await Do("maker", HttpMethod.Post, "ledger/exchange-rates", new { currencyCode = "USD", rateDate, rate });
            await Do("checker", HttpMethod.Post, $"ledger/exchange-rates/{Id(entered)}/approve", new { remarks = "ok" });
        }
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private Task Customer(string code, string currencyCode = "KES", string account = "1100") => Do("maker", HttpMethod.Post, "ledger/ar/customers",
        new { code, name = code, currencyCode, receivableAccountCode = account, paymentTermsDays = 30, creditLimit = (decimal?)null, taxNumber = "P051234567X" });

    private Task<JsonElement> Invoice(string customerCode, decimal unitPrice, string invoiceDate = "2026-12-05", string? taxCode = null) => Posted("ledger/ar/invoices", new
    {
        customerCode, invoiceDate, reference = (string?)null, description = "Work",
        lines = new[] { new { description = "Work", incomeAccountCode = "4000", quantity = 1m, unitPrice, taxCode } },
    });

    private Task<JsonElement> Receipt(string customerCode, decimal amount, Guid? invoiceId = null, decimal used = 0, string receiptDate = "2026-12-06") => Posted("ledger/ar/receipts", new
    {
        customerCode, receiptDate, amount, bankAccountCode = "1010", reference = "MPESA",
        allocations = invoiceId is null ? [] : new[] { new { invoiceId, amount = used } },
    });

    private static object Note(string partyCode, Guid? documentId, decimal unitPrice, string date = "2026-12-12", string accountCode = "4000", string? taxCode = null, string? partyNumber = null) => new
    {
        partyCode, date, documentId, partyNumber, description = "Goods returned",
        lines = new[] { new { description = "Returned", accountCode, quantity = 1m, unitPrice, taxCode } },
    };

    private static object Use(string kind, Guid sourceId, Guid documentId, decimal amount, string date = "2026-12-15") =>
        new { kind, sourceId, date, allocations = new[] { new { documentId, amount } } };

    private static object Refund(string kind, Guid sourceId, decimal amount, string date = "2026-12-15") =>
        new { kind, sourceId, date, amount, bankAccountCode = "1010", reference = "EFT-1" };

    /// <summary>What the ledger has on the customers' account equals the invoices still owed less the credit left, in the base currency.</summary>
    private async Task LedgerAgrees()
    {
        var books = await Scalar("SELECT sum(l.debit - l.credit) FROM ledger.journal_lines l JOIN ledger.accounts a ON a.id = l.account_id WHERE a.code IN ('1100', '1110')");
        var records = await Scalar("SELECT sum((gross_total - amount_paid) * exchange_rate) FROM ledger.ar_invoices WHERE journal_id IS NOT NULL")
            - await Scalar("""
                SELECT sum((r.amount - r.credit_used - coalesce((SELECT sum(a.amount) FROM ledger.ar_receipt_allocations a WHERE a.ar_receipt_id = r.id), 0)) * r.exchange_rate)
                  FROM ledger.ar_receipts r WHERE r.journal_id IS NOT NULL
                """)
            - await Scalar("SELECT sum((gross_total - credit_used) * exchange_rate) FROM ledger.trade_notes WHERE journal_id IS NOT NULL AND side = 'Receivable'");
        Assert.Equal(records, books);

        books = await Scalar("SELECT sum(l.credit - l.debit) FROM ledger.journal_lines l JOIN ledger.accounts a ON a.id = l.account_id WHERE a.code IN ('2100', '2110')");
        records = await Scalar("SELECT sum((gross_total - amount_paid) * exchange_rate) FROM ledger.ap_bills WHERE journal_id IS NOT NULL")
            - await Scalar("""
                SELECT sum((p.amount - p.credit_used - coalesce((SELECT sum(a.amount) FROM ledger.ap_payment_allocations a WHERE a.ap_payment_id = p.id), 0)) * p.exchange_rate)
                  FROM ledger.ap_payments p WHERE p.journal_id IS NOT NULL
                """)
            - await Scalar("SELECT sum((gross_total - credit_used) * exchange_rate) FROM ledger.trade_notes WHERE journal_id IS NOT NULL AND side = 'Payable'");
        Assert.Equal(records, books);
    }

    [Fact]
    public async Task Credit_note_takes_back_a_paid_invoice_and_the_credit_is_used_and_refunded()
    {
        await Customer("C1");
        var invoice = await Invoice("C1", 1_000m, taxCode: "V16"); // 1,160
        await Receipt("C1", 800m, Id(invoice), 800m); // 360 still owed

        // One person enters, another approves; nothing happens to the invoice before that.
        var entered = await Do("maker", HttpMethod.Post, "ledger/ar/credit-notes", Note("C1", Id(invoice), 500m, taxCode: "V16"));
        Assert.Equal((580m, 0m, "Pending"), (Amount(entered, "grossTotal"), Amount(entered, "available"), entered.GetProperty("status").GetString()));
        Assert.Equal("audit.maker_cannot_check", await Refused("maker", $"ledger/ar/credit-notes/{Id(entered)}/approve", new { remarks = "mine" }));
        Assert.Equal(360m, Amount(await Get($"ledger/ar/invoices/{Id(invoice)}"), "outstanding"));
        var note = await Do("checker", HttpMethod.Post, $"ledger/ar/credit-notes/{Id(entered)}/approve", new { remarks = "ok" });
        Assert.StartsWith("CN-", note.GetProperty("number").GetString(), StringComparison.Ordinal);
        Assert.Equal(["1100 0 580", "2200 80 0", "4000 500 0"], await Journal(note));
        Assert.Equal(220m, Amount(note, "available"));
        invoice = await Get($"ledger/ar/invoices/{Id(invoice)}");
        Assert.Equal((0m, 580m), (Amount(invoice, "outstanding"), Amount(invoice, "amountCredited")));
        Assert.Equal("ledger.note_too_large", await Refused("maker", "ledger/ar/credit-notes", Note("C1", Id(invoice), 581m)));

        // 100 of the 220 goes to another invoice, at once; then no more than is left can be used.
        var next = await Invoice("C1", 300m);
        var left = await Do("maker", HttpMethod.Post, "ledger/ar/credits/use", Use("Note", Id(note), Id(next), 100m));
        Assert.Equal(120m, Amount(left, "available"));
        Assert.Equal(200m, Amount(await Get($"ledger/ar/invoices/{Id(next)}"), "outstanding"));
        Assert.Equal("ledger.credit_too_small", await Refused("maker", "ledger/ar/credits/use", Use("Note", Id(note), Id(next), 121m)));
        Assert.Equal("ledger.date_before", await Refused("maker", "ledger/ar/credits/use", Use("Note", Id(note), Id(next), 1m, "2026-12-11")));
        await Customer("C9");
        var others = await Invoice("C9", 50m);
        Assert.Equal("ledger.document_of_another_party", await Refused("maker", "ledger/ar/credits/use", Use("Note", Id(note), Id(others), 10m)));

        // The rest is paid back. A second refund entered meanwhile finds nothing left.
        var second = await Do("maker", HttpMethod.Post, "ledger/ar/refunds", Refund("Note", Id(note), 60m));
        var refund = await Posted("ledger/ar/refunds", Refund("Note", Id(note), 120m));
        Assert.Equal(["1010 0 120", "1100 120 0"], await Journal(refund));
        Assert.Equal("ledger.credit_too_small", await Refused("checker", $"ledger/ar/refunds/{Id(second)}/approve", new { remarks = "ok" }));
        Assert.Equal("Rejected", (await Do("checker", HttpMethod.Post, $"ledger/ar/refunds/{Id(second)}/reject", new { remarks = "gone" })).GetProperty("status").GetString());
        Assert.Empty((await Get("ledger/ar/credits?customer=C1")).EnumerateArray());

        var uses = (await Get($"ledger/ar/credits/uses?recordId={Id(note)}")).EnumerateArray().Select(u => Amount(u, "amount")).Order().ToList();
        Assert.Equal([100m, 120m, 360m], uses);
        Assert.Single((await Get($"ledger/ar/credit-notes?documentId={Id(invoice)}")).EnumerateArray());
        Assert.DoesNotContain((await Get("ledger/ap/debit-notes")).EnumerateArray(), n => Id(n) == Id(note)); // not on the other side
        Assert.Equal(HttpStatusCode.NotFound, (await Call("maker", HttpMethod.Get, $"ledger/ap/debit-notes/{Id(note)}", null)).Status);

        // What is posted stays as it is in the database too.
        Assert.True(await SqlRefused($"UPDATE ledger.trade_notes SET net_total = 1, gross_total = 81 WHERE id = '{Id(note)}'"));
        Assert.True(await SqlRefused($"UPDATE ledger.trade_notes SET credit_used = 0 WHERE id = '{Id(note)}'"));
        Assert.True(await SqlRefused($"DELETE FROM ledger.trade_note_lines WHERE trade_note_id = '{Id(note)}'"));
        Assert.True(await SqlRefused($"UPDATE ledger.trade_refunds SET amount = 1 WHERE id = '{Id(refund)}'"));
        Assert.True(await SqlRefused("DELETE FROM ledger.credit_uses"));
        Assert.True(await SqlRefused($"UPDATE ledger.ar_invoices SET amount_credited = 0 WHERE id = '{Id(invoice)}'"));
        await LedgerAgrees();
    }

    [Fact]
    public async Task A_waiting_note_can_be_corrected_and_an_invoice_is_cancelled_with_a_note_for_all_of_it()
    {
        await Customer("C2");
        var invoice = await Invoice("C2", 400m);
        var entered = await Do("maker", HttpMethod.Post, "ledger/ar/credit-notes", Note("C2", null, 50m));
        await Task.Delay(5, Ct);
        var corrected = await Do("other", HttpMethod.Put, $"ledger/ar/credit-notes/{Id(entered)}", Note("C2", Id(invoice), 400m));
        Assert.Equal((entered.GetProperty("number").GetString(), 400m), (corrected.GetProperty("number").GetString(), Amount(corrected, "grossTotal")));
        Assert.Equal("audit.maker_cannot_check", await Refused("other", $"ledger/ar/credit-notes/{Id(entered)}/approve", new { remarks = "mine" }));
        var note = await Do("maker", HttpMethod.Post, $"ledger/ar/credit-notes/{Id(entered)}/approve", new { changedAt = corrected.GetProperty("changedAt").GetString() });

        Assert.Equal(0m, Amount(note, "available"));
        Assert.Equal(0m, Amount(await Get($"ledger/ar/invoices/{Id(invoice)}"), "outstanding"));
        Assert.Equal(HttpStatusCode.Conflict, (await Call("maker", HttpMethod.Put, $"ledger/ar/credit-notes/{Id(note)}", Note("C2", null, 1m))).Status);
        await LedgerAgrees();
    }

    [Fact]
    public async Task Two_people_using_the_same_credit_at_once_cannot_spend_it_twice()
    {
        await Customer("C3");
        var receipt = await Receipt("C3", 100m);
        var one = await Invoice("C3", 100m);
        var two = await Invoice("C3", 100m);

        var results = await Task.WhenAll(new[] { one, two }.Select(i => Call("maker", HttpMethod.Post, "ledger/ar/credits/use", Use("Settlement", Id(receipt), Id(i), 100m))));

        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.UnprocessableEntity], results.Select(r => r.Status).Order());
        Assert.Equal(0m, Amount(await Get($"ledger/ar/receipts/{Id(receipt)}"), "unallocated"));
        await LedgerAgrees();
    }

    [Fact]
    public async Task Foreign_credit_books_the_exchange_difference()
    {
        await Customer("U1", "USD", "1110");
        var first = await Invoice("U1", 100m, "2026-12-02"); // at 100
        var note = await Posted("ledger/ar/credit-notes", Note("U1", Id(first), 100m, "2026-12-12")); // at the invoice's 100, not the day's 110
        Assert.Equal(["1110 0 10000", "4000 10000 0"], await Journal(note));

        // Received at 110, used for an invoice at 100: 10 x 10 gained.
        var receipt = await Receipt("U1", 50m, receiptDate: "2026-12-11");
        var second = await Invoice("U1", 10m, "2026-12-03");
        await Do("maker", HttpMethod.Post, "ledger/ar/credits/use", Use("Settlement", Id(receipt), Id(second), 10m));
        var use = (await Get($"ledger/ar/credits/uses?recordId={Id(second)}")).EnumerateArray().Single();
        Assert.Equal(["1110 100 0", "7000 0 100"], await Journal(use));

        // The other 40 are paid back at 120: they cost 400 more than they brought in.
        var refund = await Posted("ledger/ar/refunds", Refund("Settlement", Id(receipt), 40m, "2026-12-21"));
        Assert.Equal(["1010 0 4800", "1110 4400 0", "7000 400 0"], await Journal(refund));
        await LedgerAgrees();
    }

    [Fact]
    public async Task Debit_note_and_supplier_refund_are_the_mirror_image()
    {
        await Do("maker", HttpMethod.Post, "ledger/ap/suppliers",
            new { code = "S1", name = "S1", currencyCode = "KES", payableAccountCode = "2100", paymentTermsDays = 30, taxNumber = "P059876543Y" });
        var bill = await Posted("ledger/ap/bills", new
        {
            supplierCode = "S1", supplierInvoiceNumber = "S-1", billDate = "2026-11-05", reference = (string?)null, description = "Paper",
            lines = new[] { new { description = "Paper", expenseAccountCode = "5000", quantity = 1m, unitPrice = 1_000m, taxCode = "V16" } },
        });
        await Posted("ledger/ap/payments", new
        {
            supplierCode = "S1", paymentDate = "2026-11-06", amount = 1_160m, bankAccountCode = "1010", reference = "EFT",
            allocations = new[] { new { billId = Id(bill), amount = 1_160m } },
        });

        var note = await Posted("ledger/ap/debit-notes", Note("S1", Id(bill), 100m, "2026-11-20", "5000", "V16", "SCN-7"));
        Assert.Equal(["1300 0 16", "2100 116 0", "5000 0 100"], await Journal(note));
        Assert.Equal(("SCN-7", 116m), (note.GetProperty("partyNumber").GetString(), Amount(note, "available")));

        var refund = await Posted("ledger/ap/refunds", Refund("Note", Id(note), 116m, "2026-11-25"));
        Assert.Equal(["1010 116 0", "2100 0 116"], await Journal(refund));
        await LedgerAgrees();

        // VAT returns see it as a purchase below 0.
        using var scope = fixture.Factory.Services.CreateScope();
        var documents = await scope.ServiceProvider.GetRequiredService<ITaxRegister>().ListAsync(new(2026, 11, 1), new(2026, 11, 30), Ct);
        Assert.Equal((1_000m - 100m, 160m - 16m), (documents.Sum(d => d.Net), documents.Sum(d => d.Tax)));
        Assert.Equal("SCN-7", documents.Single(d => d.IsNote).PartyInvoiceNumber);
    }
}
