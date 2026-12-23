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
/// Cash and bank and budgets through the API on PostgreSQL: bank receipts, payments and transfers with maker-checker,
/// statement import, auto and manual matching, reconciliation; budgets with approval and budget vs actual; SQL guards.
/// </summary>
[Trait("Category", "Integration")]
public sealed class CashBankBudgetApiTests(PostgresApiFixture fixture) : IClassFixture<PostgresApiFixture>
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

    private async Task SetUpAsync()
    {
        var m = Maker;
        var accounts = await Expect(await m.GetAsync("/api/v1/ledger/accounts", Ct), HttpStatusCode.OK);
        if (accounts.EnumerateArray().Any(a => a.GetProperty("code").GetString() == "1010"))
        {
            return;
        }

        foreach (var (code, type) in new[] { ("1010", "Asset"), ("1020", "Asset"), ("4100", "Income"), ("6100", "Expense"), ("6200", "Expense") })
        {
            await Expect(await m.PostAsJsonAsync("/api/v1/ledger/accounts", new { code, name = $"Account {code}", type }, Ct), HttpStatusCode.Created);
        }

        await Expect(await m.PostAsJsonAsync("/api/v1/ledger/currencies", new { code = "KES", name = "Kenya shilling", decimalPlaces = 2, isBase = true }, Ct), HttpStatusCode.Created);
        await Expect(await m.PostAsJsonAsync("/api/v1/ledger/bank/accounts", new { code = "BANK1", name = "Main", bankName = "KCB", accountNumberLast4 = "1234", glAccountCode = "1010" }, Ct),
            HttpStatusCode.Created);
        await Expect(await m.PostAsJsonAsync("/api/v1/ledger/bank/accounts", new { code = "BANK2", name = "Savings", bankName = "Equity", accountNumberLast4 = "9876", glAccountCode = "1020" }, Ct),
            HttpStatusCode.Created);
    }

    private async Task<JsonElement> PostedEntry(object entry)
    {
        var created = await Expect(await Maker.PostAsJsonAsync("/api/v1/ledger/bank/entries", entry, Ct), HttpStatusCode.Created);
        return await Expect(await Checker.PostAsJsonAsync($"/api/v1/ledger/bank/entries/{created.GetProperty("id").GetGuid()}/approve", new { remarks = "ok" }, Ct), HttpStatusCode.OK);
    }

    private async Task<List<(string Account, decimal Debit, decimal Credit)>> JournalLines(Guid journalId)
    {
        using var scope = fixture.Factory.Services.CreateScope();
        await using var conn = new NpgsqlConnection(scope.ServiceProvider.GetRequiredService<LedgerDbContext>().Database.GetConnectionString());
        await conn.OpenAsync(Ct);
        await using var cmd = new NpgsqlCommand(
            "SELECT account_code, SUM(debit), SUM(credit) FROM ledger.journal_lines WHERE journal_entry_id = @id GROUP BY account_code ORDER BY account_code", conn);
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

    [Fact]
    public async Task Bank_entries_post_and_the_statement_reconciles()
    {
        await SetUpAsync();
        var interest = await PostedEntry(new
        {
            bankAccountCode = "BANK1", kind = "Receipt", entryDate = "2026-12-03", amount = 10_000m, counterAccountCode = "4100", toBankAccountCode = (string?)null,
            description = "Interest", reference = "INT-12",
        });
        Assert.Equal([("1010", 10_000m, 0m), ("4100", 0m, 10_000m)], await JournalLines(interest.GetProperty("journalId").GetGuid()));
        var charges = await PostedEntry(new
        {
            bankAccountCode = "BANK1", kind = "Payment", entryDate = "2026-12-05", amount = 250m, counterAccountCode = "6100", toBankAccountCode = (string?)null,
            description = "Bank charges", reference = "CHG-12",
        });
        Assert.Equal([("1010", 0m, 250m), ("6100", 250m, 0m)], await JournalLines(charges.GetProperty("journalId").GetGuid()));
        var transfer = await PostedEntry(new
        {
            bankAccountCode = "BANK1", kind = "Transfer", entryDate = "2026-12-06", amount = 3_000m, counterAccountCode = (string?)null, toBankAccountCode = "BANK2",
            description = "To savings", reference = "TRF-1",
        });
        Assert.Equal([("1010", 0m, 3_000m), ("1020", 3_000m, 0m)], await JournalLines(transfer.GetProperty("journalId").GetGuid()));

        var pending = await Expect(await Maker.PostAsJsonAsync("/api/v1/ledger/bank/entries", new
        {
            bankAccountCode = "BANK1", kind = "Payment", entryDate = "2026-12-07", amount = 99m, counterAccountCode = "6100", toBankAccountCode = (string?)null,
            description = "Self-approved?", reference = (string?)null,
        }, Ct), HttpStatusCode.Created);
        var self = await Maker.PostAsJsonAsync($"/api/v1/ledger/bank/entries/{pending.GetProperty("id").GetGuid()}/approve", new { remarks = "mine" }, Ct);
        Assert.NotEqual(HttpStatusCode.OK, self.StatusCode);
        var sameBank = await Maker.PostAsJsonAsync("/api/v1/ledger/bank/entries", new
        {
            bankAccountCode = "BANK1", kind = "Transfer", entryDate = "2026-12-07", amount = 1m, counterAccountCode = (string?)null, toBankAccountCode = "BANK1",
            description = "To itself", reference = (string?)null,
        }, Ct);
        Assert.True(sameBank.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.UnprocessableEntity, $"transfer to itself gave {sameBank.StatusCode}");

        await Expect(await Maker.PostAsJsonAsync("/api/v1/ledger/bank/accounts/BANK1/statement-lines", new
        {
            lines = new[]
            {
                new { lineDate = "2026-12-03", description = "INTEREST CREDIT", reference = (string?)"INT-12", amount = 10_000m },
                new { lineDate = "2026-12-05", description = "LEDGER FEE", reference = (string?)null, amount = -250m },
                new { lineDate = "2026-12-07", description = "TRANSFER", reference = (string?)null, amount = -3_000m },
                new { lineDate = "2026-12-08", description = "UNKNOWN DEPOSIT", reference = (string?)null, amount = 500m },
            },
        }, Ct), HttpStatusCode.Created);
        var matched = await Expect(await Maker.PostAsync("/api/v1/ledger/bank/accounts/BANK1/auto-match", null, Ct), HttpStatusCode.OK);
        Assert.Equal(3, matched.GetProperty("matched").GetInt32());

        var rec = await Expect(await Maker.GetAsync("/api/v1/ledger/bank/accounts/BANK1/reconciliation?asOf=2026-12-31", Ct), HttpStatusCode.OK);
        Assert.Equal((6_750m, 7_250m, 0m, 500m, 0m), (rec.GetProperty("bookBalance").GetDecimal(), rec.GetProperty("statementBalance").GetDecimal(),
            rec.GetProperty("unmatchedBookTotal").GetDecimal(), rec.GetProperty("unmatchedStatementTotal").GetDecimal(), rec.GetProperty("difference").GetDecimal()));

        var lines = await Expect(await Maker.GetAsync("/api/v1/ledger/bank/accounts/BANK1/statement-lines", Ct), HttpStatusCode.OK);
        var fee = lines.EnumerateArray().Single(l => l.GetProperty("amount").GetDecimal() == -250m);
        var unknown = lines.EnumerateArray().Single(l => l.GetProperty("amount").GetDecimal() == 500m);
        var feeId = fee.GetProperty("id").GetGuid();
        var journalLine = fee.GetProperty("matchedJournalLineId").GetGuid();
        Assert.NotEqual(HttpStatusCode.NoContent, (await Maker.DeleteAsync($"/api/v1/ledger/bank/statement-lines/{feeId}", Ct)).StatusCode); // matched: kept
        Assert.True(await SqlRefused($"DELETE FROM ledger.bank_statement_lines WHERE id = '{feeId}'"));

        await Expect(await Maker.PostAsync($"/api/v1/ledger/bank/statement-lines/{feeId}/unmatch", null, Ct), HttpStatusCode.OK);
        rec = await Expect(await Maker.GetAsync("/api/v1/ledger/bank/accounts/BANK1/reconciliation?asOf=2026-12-31", Ct), HttpStatusCode.OK);
        Assert.Equal((-250m, 0m), (rec.GetProperty("unmatchedBookTotal").GetDecimal(), rec.GetProperty("difference").GetDecimal()));
        await Expect(await Maker.PostAsJsonAsync($"/api/v1/ledger/bank/statement-lines/{feeId}/match", new { journalLineId = journalLine }, Ct), HttpStatusCode.OK);
        var wrong = await Maker.PostAsJsonAsync($"/api/v1/ledger/bank/statement-lines/{unknown.GetProperty("id").GetGuid()}/match", new { journalLineId = journalLine }, Ct);
        Assert.NotEqual(HttpStatusCode.OK, wrong.StatusCode); // already matched, and the amount differs

        await Expect(await Maker.DeleteAsync($"/api/v1/ledger/bank/statement-lines/{unknown.GetProperty("id").GetGuid()}", Ct), HttpStatusCode.NoContent);
        rec = await Expect(await Maker.GetAsync("/api/v1/ledger/bank/accounts/BANK1/reconciliation?asOf=2026-12-31", Ct), HttpStatusCode.OK);
        Assert.Equal((6_750m, 6_750m, 0m), (rec.GetProperty("bookBalance").GetDecimal(), rec.GetProperty("statementBalance").GetDecimal(), rec.GetProperty("difference").GetDecimal()));

        // Cut-off: the transfer left our books on the 6th and the bank on the 7th, so on the 6th it is still under way.
        rec = await Expect(await Maker.GetAsync("/api/v1/ledger/bank/accounts/BANK1/reconciliation?asOf=2026-12-06", Ct), HttpStatusCode.OK);
        Assert.Equal((6_750m, 9_750m, -3_000m, 0m), (rec.GetProperty("bookBalance").GetDecimal(), rec.GetProperty("statementBalance").GetDecimal(),
            rec.GetProperty("unmatchedBookTotal").GetDecimal(), rec.GetProperty("difference").GetDecimal()));
        Assert.True(rec.GetProperty("unmatchedBookLines").EnumerateArray().Single().GetProperty("matched").GetBoolean());

        // The other way round: the bank had it on the 8th, our books on the 9th.
        await PostedEntry(new
        {
            bankAccountCode = "BANK1", kind = "Receipt", entryDate = "2026-12-09", amount = 77m, counterAccountCode = "4100", toBankAccountCode = (string?)null,
            description = "Late entry", reference = "LATE-1",
        });
        await Expect(await Maker.PostAsJsonAsync("/api/v1/ledger/bank/accounts/BANK1/statement-lines", new
        {
            lines = new[] { new { lineDate = "2026-12-08", description = "DEPOSIT", reference = (string?)null, amount = 77m } },
        }, Ct), HttpStatusCode.Created);
        matched = await Expect(await Maker.PostAsync("/api/v1/ledger/bank/accounts/BANK1/auto-match", null, Ct), HttpStatusCode.OK);
        Assert.Equal(1, matched.GetProperty("matched").GetInt32());
        rec = await Expect(await Maker.GetAsync("/api/v1/ledger/bank/accounts/BANK1/reconciliation?asOf=2026-12-08", Ct), HttpStatusCode.OK);
        Assert.Equal((77m, 0m), (rec.GetProperty("unmatchedStatementTotal").GetDecimal(), rec.GetProperty("difference").GetDecimal()));
        rec = await Expect(await Maker.GetAsync("/api/v1/ledger/bank/accounts/BANK1/reconciliation?asOf=2026-12-09", Ct), HttpStatusCode.OK);
        Assert.Equal((0, 0, 0m), (rec.GetProperty("unmatchedBookLines").GetArrayLength(), rec.GetProperty("unmatchedStatementLines").GetArrayLength(),
            rec.GetProperty("difference").GetDecimal()));

        // Transfers show on both accounts.
        var savings = await Expect(await Maker.GetAsync("/api/v1/ledger/bank/entries?bankAccount=BANK2", Ct), HttpStatusCode.OK);
        Assert.Equal(("TRF-1", "maker"), (savings.EnumerateArray().Single().GetProperty("reference").GetString(), savings[0].GetProperty("createdBy").GetString()));

        Assert.True(await SqlRefused("UPDATE ledger.bank_entries SET amount = 1 WHERE reference = 'INT-12'"));
        Assert.True(await SqlRefused("DELETE FROM ledger.bank_entries WHERE reference = 'CHG-12'"));
        Assert.True(await SqlRefused("UPDATE ledger.bank_accounts SET gl_account_code = '1020' WHERE code = 'BANK1'"));
        Assert.True(await SqlRefused("DELETE FROM ledger.bank_accounts WHERE code = 'BANK2'"));
        Assert.True(await SqlRefused("UPDATE ledger.bank_statement_lines SET amount = 1"));
        Assert.False(await SqlRefused("UPDATE ledger.bank_accounts SET name = 'Main current account' WHERE code = 'BANK1'"));
    }

    [Fact]
    public async Task Budget_is_approved_by_another_user_and_compared_with_actuals()
    {
        await SetUpAsync();
        await PostedEntry(new
        {
            bankAccountCode = "BANK1", kind = "Payment", entryDate = "2027-01-10", amount = 70_000m, counterAccountCode = "6200", toBankAccountCode = (string?)null,
            description = "January rent", reference = "RENT-01",
        });

        var bad = await Maker.PostAsJsonAsync("/api/v1/ledger/budgets", new
        {
            code = "BAD", name = "Wrong months", startMonth = "2027-01-01", months = 2, lines = new[] { new { accountCode = "6200", amounts = (decimal[]?)[1m, 2m, 3m], total = (decimal?)null } },
        }, Ct);
        Assert.True(bad.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.UnprocessableEntity, $"3 amounts for 2 months gave {bad.StatusCode}");

        var budget = await Expect(await Maker.PostAsJsonAsync("/api/v1/ledger/budgets", new
        {
            code = "FY27", name = "Budget 2027", startMonth = "2027-01-01", months = 12, lines = new object[]
            {
                new { accountCode = "6200", amounts = (decimal[]?)null, total = (decimal?)720_000m },
                new { accountCode = "4100", amounts = (decimal[]?)[5_000m, 5_000m, 5_000m, 5_000m, 5_000m, 5_000m, 5_000m, 5_000m, 5_000m, 5_000m, 5_000m, 5_000m], total = (decimal?)null },
            },
        }, Ct), HttpStatusCode.Created);
        Assert.Equal((780_000m, "2027-12-31"), (budget.GetProperty("total").GetDecimal(), budget.GetProperty("endDate").GetString()));
        Assert.Equal(60_000m, budget.GetProperty("lines").EnumerateArray().Single(l => l.GetProperty("accountCode").GetString() == "6200").GetProperty("amounts")[0].GetDecimal());

        Assert.NotEqual(HttpStatusCode.OK, (await Maker.PostAsJsonAsync("/api/v1/ledger/budgets/FY27/approve", new { remarks = "mine" }, Ct)).StatusCode);
        await Expect(await Checker.PostAsJsonAsync("/api/v1/ledger/budgets/FY27/approve", new { remarks = "ok" }, Ct), HttpStatusCode.OK);

        var vs = await Expect(await Maker.GetAsync("/api/v1/ledger/budgets/FY27/vs-actual?from=2027-01-01&to=2027-01-31", Ct), HttpStatusCode.OK);
        var rent = vs.GetProperty("rows").EnumerateArray().Single(r => r.GetProperty("accountCode").GetString() == "6200");
        Assert.Equal((60_000m, 70_000m), (rent.GetProperty("budget").GetDecimal(), rent.GetProperty("actual").GetDecimal()));

        // Closing the year empties the account, but the budget report still shows what was spent.
        await Expect(await Maker.PostAsJsonAsync("/api/v1/ledger/accounts", new { code = "3100", name = "Retained earnings", type = "Equity" }, Ct), HttpStatusCode.Created);
        await Expect(await Maker.PostAsJsonAsync("/api/v1/ledger/periods", new { code = "2027-12", startDate = "2027-12-01", endDate = "2027-12-31" }, Ct), HttpStatusCode.Created);
        var closed = await Expect(await Maker.PostAsJsonAsync("/api/v1/ledger/year-end-close", new { yearEnd = "2027-12-31" }, Ct), HttpStatusCode.OK);
        Assert.NotEqual(JsonValueKind.Null, closed.GetProperty("journalId").ValueKind);
        var balances = await Expect(await Maker.GetAsync("/api/v1/ledger/reports/trial-balance?to=2027-12-31", Ct), HttpStatusCode.OK);
        Assert.DoesNotContain(balances.GetProperty("rows").EnumerateArray(), r => r.GetProperty("accountCode").GetString() == "6200");
        vs = await Expect(await Maker.GetAsync("/api/v1/ledger/budgets/FY27/vs-actual", Ct), HttpStatusCode.OK);
        Assert.Equal(70_000m, vs.GetProperty("rows").EnumerateArray().Single(r => r.GetProperty("accountCode").GetString() == "6200").GetProperty("actual").GetDecimal());

        var edited = await Expect(await Maker.PutAsJsonAsync("/api/v1/ledger/budgets/FY27", new
        {
            name = "Budget 2027 (revised)", lines = new[] { new { accountCode = "6200", amounts = (decimal[]?)null, total = (decimal?)840_000m } },
        }, Ct), HttpStatusCode.OK);
        Assert.Equal(("Pending", "maker"), (edited.GetProperty("status").GetString(), edited.GetProperty("changedBy").GetString())); // back for approval

        Assert.True(await SqlRefused("DELETE FROM ledger.budgets WHERE code = 'FY27'"));
        Assert.True(await SqlRefused("UPDATE ledger.budgets SET months = 6 WHERE code = 'FY27'"));
        Assert.Equal(HttpStatusCode.Conflict, (await Maker.PostAsJsonAsync("/api/v1/ledger/budgets", new
        {
            code = "fy27", name = "Again", startMonth = "2027-01-01", months = 12, lines = new[] { new { accountCode = "6200", amounts = (decimal[]?)null, total = (decimal?)1m } },
        }, Ct)).StatusCode);
    }
}
