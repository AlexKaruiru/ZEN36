using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Ledger.Infrastructure;

namespace Zen36.IntegrationTests;

/// <summary>
/// Documents that wait for approval can be corrected: same number, new content and lines, waiting again for someone other
/// than whoever corrected them. A checker who looked at the version before is refused, and nothing changes after the decision.
/// </summary>
[Trait("Category", "Integration")]
public sealed class CorrectionApiTests(PostgresApiFixture fixture) : IClassFixture<PostgresApiFixture>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<JsonElement> Send(string user, HttpMethod method, string path, object? body, HttpStatusCode expected)
    {
        using var client = fixture.Factory.CreateClient();
        client.DefaultRequestHeaders.Add(HttpCurrentUser.DevUserHeader, user);
        using var request = new HttpRequestMessage(method, "/api/v1/" + path) { Content = body is null ? null : JsonContent.Create(body) };
        var response = await client.SendAsync(request, Ct);
        var text = await response.Content.ReadAsStringAsync(Ct);
        Assert.True(response.StatusCode == expected, $"{user} {method} {path}: {(int)response.StatusCode} {text}");
        return text.Length == 0 ? default : JsonDocument.Parse(text).RootElement.Clone();
    }

    private Task<JsonElement> Create(string path, object body) => Send("alice", HttpMethod.Post, path, body, HttpStatusCode.Created);

    private async Task<string?> Refused(string user, HttpMethod method, string path, object? body, HttpStatusCode expected) =>
        (await Send(user, method, path, body, expected)).GetProperty("code").GetString();

    private async Task<T> Sql<T>(Func<NpgsqlConnection, Task<T>> work)
    {
        using var scope = fixture.Factory.Services.CreateScope();
        await using var connection = new NpgsqlConnection(scope.ServiceProvider.GetRequiredService<LedgerDbContext>().Database.GetConnectionString());
        await connection.OpenAsync(Ct);
        return await work(connection);
    }

    private Task<bool> SqlRefused(string sql) => Sql(async c =>
    {
        try
        {
            await using var command = new NpgsqlCommand(sql, c);
            await command.ExecuteNonQueryAsync(Ct);
            return false;
        }
        catch (PostgresException)
        {
            return true;
        }
    });

    private Task<string?> Scalar(string sql) => Sql(async c =>
    {
        await using var command = new NpgsqlCommand(sql, c);
        return (await command.ExecuteScalarAsync(Ct))?.ToString();
    });

    private static object Seen(JsonElement record) => new { remarks = "ok", changedAt = record.GetProperty("changedAt").GetString() };

    private async Task SetUpAsync()
    {
        if (await Scalar("SELECT 1 FROM ledger.accounts WHERE code = '1010'") is not null)
        {
            return;
        }

        foreach (var (code, type) in new[] { ("1010", "Asset"), ("1020", "Asset"), ("1100", "Asset"), ("1200", "Asset"), ("2100", "Liability"), ("2150", "Liability"), ("4000", "Income"),
                     ("5100", "Expense"), ("5200", "Expense"), ("5900", "Expense") })
        {
            await Create("ledger/accounts", new { code, name = $"Account {code}", type });
        }

        await Create("ledger/currencies", new { code = "KES", name = "Kenya shilling", decimalPlaces = 2, isBase = true });
        foreach (var code in new[] { "C1", "C2", "C3" })
        {
            await Create("ledger/ar/customers", new { code, name = code, currencyCode = "KES", receivableAccountCode = "1100", paymentTermsDays = 30, creditLimit = 1000m, taxNumber = (string?)null });
        }

        foreach (var code in new[] { "S1", "S2" })
        {
            await Create("ledger/ap/suppliers", new { code, name = code, currencyCode = "KES", payableAccountCode = "2100", paymentTermsDays = 30, taxNumber = (string?)null });
        }

        foreach (var (code, gl) in new[] { ("BANK1", "1010"), ("BANK2", "1020") })
        {
            await Create("ledger/bank/accounts", new { code, name = code, bankName = "Test bank", accountNumberLast4 = "1234", currencyCode = "KES", glAccountCode = gl });
        }

        foreach (var code in new[] { "MAIN", "SHOP" })
        {
            await Create("inv/warehouses", new { code, name = code });
        }

        foreach (var code in new[] { "PAPER", "PEN" })
        {
            await Create("inv/items", new { code, name = code, unit = "each", inventoryAccountCode = "1200", adjustmentAccountCode = "5900", reorderLevel = (decimal?)null });
        }
    }

    private static object Invoice(string customer, params decimal[] prices) => new
    {
        customerCode = customer, invoiceDate = "2026-12-05", reference = "LPO", description = "Work",
        lines = prices.Select((p, i) => new { description = $"Line {i + 1}", incomeAccountCode = "4000", quantity = 1m, unitPrice = p, taxCode = (string?)null }),
    };

    private static object Bill(string supplier, string number, params decimal[] prices) => new
    {
        supplierCode = supplier, supplierInvoiceNumber = number, billDate = "2026-12-05", reference = (string?)null, description = "Goods",
        lines = prices.Select((p, i) => new { description = $"Line {i + 1}", expenseAccountCode = "5200", quantity = 1m, unitPrice = p, taxCode = (string?)null }),
    };

    private static object PurchaseOrder(string supplier, params (string Item, decimal Quantity)[] lines) => new
    {
        supplierCode = supplier, orderDate = "2026-12-05", expectedDate = (string?)null, warehouseCode = "MAIN", reference = (string?)null, notes = (string?)null,
        lines = lines.Select(l => new { itemCode = l.Item, expenseAccountCode = (string?)null, description = l.Item, quantity = l.Quantity, unitPrice = 10m, taxCode = (string?)null }),
    };

    private static object SalesOrder(string customer, params (string Item, decimal Quantity)[] lines) => new
    {
        customerCode = customer, orderDate = "2026-12-05", expectedDate = (string?)null, warehouseCode = "MAIN", reference = (string?)null, notes = (string?)null,
        lines = lines.Select(l => new { itemCode = l.Item, incomeAccountCode = "4000", description = l.Item, quantity = l.Quantity, unitPrice = 10m, taxCode = (string?)null }),
    };

    private static object StockReceipt(string warehouse, params (string Item, decimal Quantity)[] lines) => new
    {
        kind = "Receipt", date = "2026-12-05", warehouseCode = warehouse, toWarehouseCode = (string?)null, contraAccountCode = "2150", reference = (string?)null, notes = (string?)null,
        lines = lines.Select(l => new { itemCode = l.Item, quantity = l.Quantity, unitCost = (decimal?)5m }),
    };

    /// <summary>Alice enters, Bob corrects (another party, more lines), and each rule on the way is checked. Returns the approved record.</summary>
    private async Task<JsonElement> Story(string path, object first, object second, string table, string? lineTable, string link, int lines)
    {
        var entered = await Create(path, first);
        Assert.Equal("Pending", entered.GetProperty("status").GetString());
        Assert.Equal("alice", entered.GetProperty("changedBy").GetString());
        var id = entered.GetProperty("id").GetGuid();
        var one = $"{path}/{id}";
        await Task.Delay(5, Ct);

        var corrected = await Send("bob", HttpMethod.Put, one, second, HttpStatusCode.OK);
        Assert.Equal(entered.GetProperty("number").GetString(), corrected.GetProperty("number").GetString());
        Assert.Equal("Pending", corrected.GetProperty("status").GetString());
        Assert.Equal(("alice", "bob"), (corrected.GetProperty("createdBy").GetString(), corrected.GetProperty("changedBy").GetString()));
        var read = await Send("carol", HttpMethod.Get, one, null, HttpStatusCode.OK);
        if (lineTable is not null)
        {
            Assert.Equal(lines.ToString(), await Scalar($"SELECT count(*) FROM {lineTable} WHERE {link} = '{id}'"));
            var log = await Scalar($"SELECT old_values FROM {table.Split('.')[0]}.audit_log WHERE entity_id = '{id}' AND changed_by = 'bob' AND old_values::text LIKE '%[{{%'");
            Assert.NotNull(log); // the lines that were replaced are still known
        }

        Assert.Equal("audit.maker_cannot_check", await Refused("bob", HttpMethod.Post, one + "/approve", Seen(read), HttpStatusCode.UnprocessableEntity));
        Assert.Equal("audit.changed_since_seen", await Refused("carol", HttpMethod.Post, one + "/approve", Seen(entered), HttpStatusCode.Conflict));
        Assert.Equal("audit.changed_since_seen", await Refused("carol", HttpMethod.Post, one + "/reject", Seen(entered), HttpStatusCode.Conflict));

        // Whoever entered it may approve what someone else made of it; the version just read is accepted.
        var approved = await Send("alice", HttpMethod.Post, one + "/approve", Seen(read), HttpStatusCode.OK);
        Assert.Equal("Approved", approved.GetProperty("status").GetString());

        Assert.Equal("audit.wrong_status", await Refused("bob", HttpMethod.Put, one, second, HttpStatusCode.Conflict));
        Assert.True(await SqlRefused($"UPDATE {table} SET number = 'X' WHERE id = '{id}'"));
        if (lineTable is not null)
        {
            Assert.True(await SqlRefused($"DELETE FROM {lineTable} WHERE {link} = '{id}'"));
        }

        return approved;
    }

    [Fact]
    public async Task Every_kind_of_waiting_document_can_be_corrected_until_it_is_decided()
    {
        await SetUpAsync();

        var invoice = await Story("ledger/ar/invoices", Invoice("C1", 100m), Invoice("C2", 200m, 50m), "ledger.ar_invoices", "ledger.ar_invoice_lines", "ar_invoice_id", 2);
        Assert.Equal(("C2", 250m), (invoice.GetProperty("customerCode").GetString(), invoice.GetProperty("outstanding").GetDecimal()));
        Assert.Equal("250.0000", await Scalar($"SELECT sum(debit)::numeric(19,4) FROM ledger.journal_lines WHERE journal_entry_id = '{invoice.GetProperty("journalId").GetGuid()}'"));

        object Receipt(decimal amount, params (Guid Id, decimal Amount)[] to) => new
        {
            customerCode = "C2", receiptDate = "2026-12-06", amount, bankAccountCode = "1010", reference = "MP", allocations = to.Select(a => new { invoiceId = a.Id, amount = a.Amount }),
        };
        var owed = invoice.GetProperty("id").GetGuid();
        await Story("ledger/ar/receipts", Receipt(300m, (owed, 250m)), Receipt(100m, (owed, 100m)), "ledger.ar_receipts", "ledger.ar_receipt_allocations", "ar_receipt_id", 1);
        Assert.Equal(150m, (await Send("alice", HttpMethod.Get, $"ledger/ar/invoices/{owed}", null, HttpStatusCode.OK)).GetProperty("outstanding").GetDecimal());

        // The supplier's own number stays the same: it is not a duplicate of itself.
        var bill = await Story("ledger/ap/bills", Bill("S1", "SI-1", 70m), Bill("S1", "SI-1", 80m, 20m), "ledger.ap_bills", "ledger.ap_bill_lines", "ap_bill_id", 2);
        object Payment(decimal amount) => new
        {
            supplierCode = "S1", paymentDate = "2026-12-06", amount, bankAccountCode = "1010", reference = (string?)null, allocations = new[] { new { billId = bill.GetProperty("id").GetGuid(), amount } },
        };
        await Story("ledger/ap/payments", Payment(90m), Payment(40m), "ledger.ap_payments", "ledger.ap_payment_allocations", "ap_payment_id", 1);

        object Entry(string kind, decimal amount) => new
        {
            kind, bankAccountCode = "BANK1", toBankAccountCode = kind == "Transfer" ? "BANK2" : null, counterAccountCode = kind == "Transfer" ? null : "5200",
            entryDate = "2026-12-06", amount, description = "Entry", reference = (string?)null,
        };
        var entry = await Story("ledger/bank/entries", Entry("Payment", 10m), Entry("Transfer", 25m), "ledger.bank_entries", null, "", 0);
        Assert.Equal(("Transfer", 25m), (entry.GetProperty("kind").GetString(), entry.GetProperty("amount").GetDecimal()));

        await Story("proc/purchase-orders", PurchaseOrder("S1", ("PAPER", 5m)), PurchaseOrder("S2", ("PEN", 7m), ("PAPER", 1m)), "proc.purchase_orders", "proc.purchase_order_lines", "order_id", 2);
        await Story("sales/sales-orders", SalesOrder("C1", ("PAPER", 5m), ("PEN", 1m)), SalesOrder("C2", ("PEN", 7m)), "sales.sales_orders", "sales.sales_order_lines", "order_id", 1);
        var stock = await Story("inv/stock-documents", StockReceipt("MAIN", ("PAPER", 5m)), StockReceipt("SHOP", ("PAPER", 6m), ("PEN", 2m)), "inv.stock_documents", "inv.stock_document_lines", "document_id", 2);
        Assert.Equal(40m, stock.GetProperty("totalValue").GetDecimal());
    }

    [Fact]
    public async Task Corrections_go_through_the_same_checks_as_new_documents()
    {
        await SetUpAsync();
        var invoice = $"ledger/ar/invoices/{(await Create("ledger/ar/invoices", Invoice("C3", 900m))).GetProperty("id").GetGuid()}";

        // Its own 900 does not count against the limit of 1,000; what goes over it does.
        await Send("alice", HttpMethod.Put, invoice, Invoice("C3", 950m), HttpStatusCode.OK);
        Assert.Equal("ledger.credit_limit_exceeded", await Refused("alice", HttpMethod.Put, invoice, Invoice("C3", 1001m), HttpStatusCode.UnprocessableEntity));
        Assert.Equal(950m, (await Send("alice", HttpMethod.Get, invoice, null, HttpStatusCode.OK)).GetProperty("grossTotal").GetDecimal());

        await Create("ledger/ap/bills", Bill("S2", "TAKEN", 10m));
        var bill = await Create("ledger/ap/bills", Bill("S2", "MINE", 10m));
        Assert.Equal("ledger.bill_duplicate", await Refused("alice", HttpMethod.Put, $"ledger/ap/bills/{bill.GetProperty("id").GetGuid()}", Bill("S2", "TAKEN", 10m), HttpStatusCode.Conflict));

        var stock = await Create("inv/stock-documents", StockReceipt("MAIN", ("PAPER", 1m)));
        var issue = new
        {
            kind = "Issue", date = "2026-12-05", warehouseCode = "MAIN", toWarehouseCode = (string?)null, contraAccountCode = "5200", reference = (string?)null, notes = (string?)null,
            lines = new[] { new { itemCode = "PAPER", quantity = 1m, unitCost = (decimal?)null } },
        };
        Assert.Equal("inv.kind_fixed", await Refused("alice", HttpMethod.Put, $"inv/stock-documents/{stock.GetProperty("id").GetGuid()}", issue, HttpStatusCode.UnprocessableEntity));

        await Send("alice", HttpMethod.Put, $"proc/purchase-orders/{Guid.NewGuid()}", PurchaseOrder("S1", ("PAPER", 5m)), HttpStatusCode.NotFound);

        // Rejected is decided too.
        var order = await Create("proc/purchase-orders", PurchaseOrder("S1", ("PAPER", 5m)));
        var one = $"proc/purchase-orders/{order.GetProperty("id").GetGuid()}";
        await Send("bob", HttpMethod.Post, one + "/reject", new { remarks = "no" }, HttpStatusCode.OK);
        Assert.Equal("audit.wrong_status", await Refused("alice", HttpMethod.Put, one, PurchaseOrder("S1", ("PAPER", 6m)), HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task A_bill_made_from_a_purchase_order_is_not_corrected_on_its_own()
    {
        await SetUpAsync();
        var order = await Create("proc/purchase-orders", PurchaseOrder("S1", ("PAPER", 5m)));
        var id = order.GetProperty("id").GetGuid();
        await Send("bob", HttpMethod.Post, $"proc/purchase-orders/{id}/approve", null, HttpStatusCode.OK);
        var receipt = await Create("proc/goods-receipts", new { orderId = id, date = "2026-12-06", notes = (string?)null, lines = new[] { new { lineNo = 1, quantity = 5m } } });
        await Send("bob", HttpMethod.Post, $"proc/goods-receipts/{receipt.GetProperty("id").GetGuid()}/approve", null, HttpStatusCode.OK);
        var matched = await Create("proc/supplier-invoices", new
        {
            orderId = id, supplierInvoiceNumber = "FROM-PO", invoiceDate = "2026-12-07", lines = new[] { new { lineNo = 1, quantity = 5m, unitPrice = 10m } },
        });

        var path = $"ledger/ap/bills/{matched.GetProperty("billId").GetGuid()}";
        Assert.Equal("proc", (await Send("alice", HttpMethod.Get, path, null, HttpStatusCode.OK)).GetProperty("sourceModule").GetString());
        Assert.Equal("ledger.from_other_module", await Refused("alice", HttpMethod.Put, path, Bill("S1", "FROM-PO", 1m), HttpStatusCode.UnprocessableEntity));
        await Send("bob", HttpMethod.Post, path + "/approve", null, HttpStatusCode.OK);
    }

    /// <summary>One corrects while the other approves: whichever comes second is refused, and the ledger has what the document says.</summary>
    [Fact]
    public async Task Correcting_and_approving_at_the_same_moment_never_post_the_old_amount()
    {
        await SetUpAsync();
        for (var i = 0; i < 8; i++)
        {
            var bill = await Create("ledger/ap/bills", Bill("S1", $"RACE-{i}", 10m));
            var path = $"ledger/ap/bills/{bill.GetProperty("id").GetGuid()}";
            using var bob = fixture.Factory.CreateClient();
            bob.DefaultRequestHeaders.Add(HttpCurrentUser.DevUserHeader, "bob");
            using var alice = fixture.Factory.CreateClient();
            alice.DefaultRequestHeaders.Add(HttpCurrentUser.DevUserHeader, "alice");
            var results = await Task.WhenAll(
                bob.PostAsJsonAsync($"/api/v1/{path}/approve", Seen(bill), Ct),
                alice.PutAsJsonAsync($"/api/v1/{path}", Bill("S1", $"RACE-{i}", 99m), Ct));
            Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Conflict], results.Select(r => r.StatusCode).Order());

            var now = await Send("alice", HttpMethod.Get, path, null, HttpStatusCode.OK);
            if (now.GetProperty("status").GetString() == "Approved")
            {
                Assert.Equal(10m, now.GetProperty("grossTotal").GetDecimal());
            }
            else
            {
                Assert.Equal(99m, now.GetProperty("grossTotal").GetDecimal());
                Assert.Equal(JsonValueKind.Null, now.GetProperty("journalId").ValueKind);
            }
        }
    }
}
