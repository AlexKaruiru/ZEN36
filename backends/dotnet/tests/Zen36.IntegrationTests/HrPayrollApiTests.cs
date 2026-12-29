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
/// HR and payroll through the API on PostgreSQL: pay items (fixed allowance, % pension with employer match, banded income
/// tax with relief, fixed loan), employees with assignments, a payroll run calculated to the cent, maker-checker posting,
/// the salary journal, leavers left out, a rate change by effective date, and the SQL guards.
/// </summary>
[Trait("Category", "Integration")]
public sealed class HrPayrollApiTests(PostgresApiFixture fixture) : IClassFixture<PostgresApiFixture>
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

    private async Task PayItem(string code, string name, string kind, string method, string basis, bool taxable, bool reducesTaxable, bool appliesToAll, int sequence,
        string? expense, string? liability, object? rate)
    {
        await Expect(await Maker.PostAsJsonAsync("/api/v1/hr/pay-items", new
        {
            code, name, kind, method, basis, taxable, reducesTaxable, appliesToAll, sequence, expenseAccountCode = expense, liabilityAccountCode = liability,
        }, Ct), HttpStatusCode.Created);
        if (rate is not null)
        {
            await Expect(await Maker.PostAsJsonAsync($"/api/v1/hr/pay-items/{code}/rates", rate, Ct), HttpStatusCode.OK);
        }
    }

    private static JsonElement Slip(JsonElement run, string employee) =>
        run.GetProperty("payslips").EnumerateArray().Single(p => p.GetProperty("employeeCode").GetString() == employee);

    private static decimal Line(JsonElement slip, string item) =>
        slip.GetProperty("lines").EnumerateArray().Where(l => l.GetProperty("payItemCode").GetString() == item).Sum(l => l.GetProperty("amount").GetDecimal());

    [Fact]
    public async Task Payroll_run_calculates_to_the_cent_and_posts_the_salary_journal()
    {
        foreach (var (code, type) in new[] { ("2300", "Liability"), ("2310", "Liability"), ("2320", "Liability"), ("2330", "Liability"), ("6000", "Expense"), ("6010", "Expense"), ("6020", "Expense") })
        {
            await Expect(await Maker.PostAsJsonAsync("/api/v1/ledger/accounts", new { code, name = $"Account {code}", type }, Ct), HttpStatusCode.Created);
        }

        await Expect(await Maker.PostAsJsonAsync("/api/v1/ledger/currencies", new { code = "KES", name = "Kenya shilling", decimalPlaces = 2, isBase = true }, Ct), HttpStatusCode.Created);

        await PayItem("HOUSE", "House allowance", "Earning", "Fixed", "Basic", true, false, false, 1, "6010", null, null);
        await PayItem("PENS", "Pension (employee)", "Deduction", "Percent", "Basic", false, true, true, 1, null, "2310",
            new { effectiveFrom = "2026-01-01", rate = (decimal?)5m, cap = (decimal?)null, relief = (decimal?)null, bands = (object[]?)null });
        await PayItem("PENSER", "Pension (employer)", "EmployerCost", "Percent", "Basic", false, false, true, 2, "6020", "2310",
            new { effectiveFrom = "2026-01-01", rate = (decimal?)5m, cap = (decimal?)null, relief = (decimal?)null, bands = (object[]?)null });
        await PayItem("LOAN", "Staff loan", "Deduction", "Fixed", "Basic", false, false, false, 3, null, "2330", null);
        await PayItem("PAYE", "Income tax", "Deduction", "Bands", "Taxable", false, false, true, 1, null, "2320", new
        {
            effectiveFrom = "2026-01-01", rate = (decimal?)null, cap = (decimal?)null, relief = (decimal?)2_400m,
            bands = new[] { new { from = 0m, rate = 10m }, new { from = 24_000m, rate = 25m }, new { from = 32_333m, rate = 30m } },
        });
        Assert.Equal(HttpStatusCode.Conflict, (await Maker.PostAsJsonAsync("/api/v1/hr/pay-items", new
        {
            code = "paye", name = "Again", kind = "Deduction", method = "Fixed", basis = "Basic", taxable = false, reducesTaxable = false, appliesToAll = false, sequence = 1,
            expenseAccountCode = (string?)null, liabilityAccountCode = "2320",
        }, Ct)).StatusCode);

        await Expect(await Maker.PostAsJsonAsync("/api/v1/hr/employees", new
        {
            code = "E1", name = "Achieng Otieno", department = "Finance", jobTitle = "Accountant", hireDate = "2025-03-01", exitDate = (string?)null, basicSalary = 100_000m,
        }, Ct), HttpStatusCode.Created);
        await Expect(await Maker.PutAsJsonAsync("/api/v1/hr/employees/E1/pay-items", new
        {
            items = new[] { new { payItemCode = "HOUSE", amount = (decimal?)20_000m }, new { payItemCode = "LOAN", amount = (decimal?)3_000m } },
        }, Ct), HttpStatusCode.OK);
        await Expect(await Maker.PostAsJsonAsync("/api/v1/hr/employees", new
        {
            code = "E2", name = "Brian Mwangi", department = "Stores", jobTitle = "Storekeeper", hireDate = "2026-12-01", exitDate = (string?)null, basicSalary = 30_000m,
        }, Ct), HttpStatusCode.Created);
        await Expect(await Maker.PostAsJsonAsync("/api/v1/hr/employees", new
        {
            code = "E3", name = "Left In November", department = (string?)null, jobTitle = (string?)null, hireDate = "2024-01-01", exitDate = (string?)"2026-11-30", basicSalary = 50_000m,
        }, Ct), HttpStatusCode.Created);

        Assert.NotEqual(HttpStatusCode.Created, (await Maker.PostAsJsonAsync("/api/v1/hr/payroll-runs", new { period = "2026-12-15", payDate = "2026-12-28" }, Ct)).StatusCode);

        var preview = await Expect(await Maker.GetAsync("/api/v1/hr/payroll-runs/preview?period=2026-12-01&payDate=2026-12-28", Ct), HttpStatusCode.OK);
        Assert.Equal(112_491.65m, preview.GetProperty("netTotal").GetDecimal());

        var run = await Expect(await Maker.PostAsJsonAsync("/api/v1/hr/payroll-runs", new { period = "2026-12-01", payDate = "2026-12-28" }, Ct), HttpStatusCode.Created);
        Assert.Equal(2, run.GetProperty("payslips").GetArrayLength()); // E3 left before December

        // E1: gross 120,000; pension 5,000 lowers taxable to 115,000; PAYE = 2,400 + 2,083.25 + 24,800.10 - 2,400 relief.
        var e1 = Slip(run, "E1");
        Assert.Equal((120_000m, 115_000m, 26_883.35m, 5_000m, 3_000m, 5_000m), (e1.GetProperty("gross").GetDecimal(), e1.GetProperty("taxable").GetDecimal(),
            Line(e1, "PAYE"), Line(e1, "PENS"), Line(e1, "LOAN"), e1.GetProperty("employerCost").GetDecimal()));
        Assert.Equal((34_883.35m, 85_116.65m), (e1.GetProperty("deductions").GetDecimal(), e1.GetProperty("net").GetDecimal()));
        var e2 = Slip(run, "E2");
        Assert.Equal((1_125m, 27_375m), (Line(e2, "PAYE"), e2.GetProperty("net").GetDecimal()));
        Assert.Equal((150_000m, 37_508.35m, 6_500m, 112_491.65m), (run.GetProperty("grossTotal").GetDecimal(), run.GetProperty("deductionsTotal").GetDecimal(),
            run.GetProperty("employerCostTotal").GetDecimal(), run.GetProperty("netTotal").GetDecimal()));

        var runId = run.GetProperty("id").GetGuid();
        Assert.NotEqual(HttpStatusCode.OK, (await Maker.PostAsJsonAsync($"/api/v1/hr/payroll-runs/{runId}/approve", new { remarks = "mine" }, Ct)).StatusCode);
        var posted = await Expect(await Checker.PostAsJsonAsync($"/api/v1/hr/payroll-runs/{runId}/approve", new { remarks = "ok" }, Ct), HttpStatusCode.OK);
        Assert.Equal(
            [("2300", 0m, 112_491.65m), ("2310", 0m, 13_000m), ("2320", 0m, 28_008.35m), ("2330", 0m, 3_000m), ("6000", 130_000m, 0m), ("6010", 20_000m, 0m), ("6020", 6_500m, 0m)],
            await JournalLines(posted.GetProperty("journalId").GetGuid()));
        Assert.NotEqual(HttpStatusCode.Created, (await Maker.PostAsJsonAsync("/api/v1/hr/payroll-runs", new { period = "2026-12-01", payDate = "2026-12-29" }, Ct)).StatusCode);

        Assert.Equal("maker", posted.GetProperty("changedBy").GetString());
        var own = await Expect(await Maker.GetAsync("/api/v1/hr/employees/E1/payslips", Ct), HttpStatusCode.OK);
        Assert.Equal(85_116.65m, Assert.Single(own.EnumerateArray()).GetProperty("payslip").GetProperty("net").GetDecimal());
        Assert.Equal(0, (await Expect(await Maker.GetAsync("/api/v1/hr/employees/E3/payslips", Ct), HttpStatusCode.OK)).GetArrayLength());
        Assert.Equal(7, (await Expect(await Maker.GetAsync("/api/v1/hr/accounts", Ct), HttpStatusCode.OK)).GetArrayLength());
        await Expect(await Maker.PutAsJsonAsync("/api/v1/hr/pay-items/LOAN", new { name = "Loan", sequence = 4, expenseAccountCode = (string?)null, liabilityAccountCode = "2330" }, Ct), HttpStatusCode.OK);

        // Pension goes to 6% from January: a new rate version, no code change; December stays as posted.
        await Expect(await Maker.PostAsJsonAsync("/api/v1/hr/pay-items/PENS/rates",
            new { effectiveFrom = "2027-01-01", rate = (decimal?)6m, cap = (decimal?)null, relief = (decimal?)null, bands = (object[]?)null }, Ct), HttpStatusCode.OK);
        var january = await Expect(await Maker.GetAsync("/api/v1/hr/payroll-runs/preview?period=2027-01-01&payDate=2027-01-28", Ct), HttpStatusCode.OK);
        Assert.Equal(6_000m, Line(Slip(january, "E1"), "PENS"));

        // The returns: older items say which tax they are for, the missing Kenyan ones are added, and Tax starts from what payroll owes.
        var accounts = new { expenseAccountCode = "6020", incomeTaxAccountCode = "2320", pensionAccountCode = "2310", healthAccountCode = "2330", housingLevyAccountCode = "2330", trainingLevyAccountCode = "2330" };
        await Expect(await Maker.PostAsJsonAsync("/api/v1/hr/pay-items/kenya", accounts, Ct), HttpStatusCode.Conflict);
        await Expect(await Maker.PutAsJsonAsync("/api/v1/hr/pay-items/PAYE", new { name = "Income tax", sequence = 1, liabilityAccountCode = "2320", tax = "IncomeTax" }, Ct), HttpStatusCode.OK);
        await Expect(await Maker.PutAsJsonAsync("/api/v1/hr/pay-items/PENS", new { name = "Pension (employee)", sequence = 1, liabilityAccountCode = "2310", tax = "Pension" }, Ct), HttpStatusCode.OK);
        await Expect(await Maker.PutAsJsonAsync("/api/v1/hr/pay-items/PENSER", new { name = "Pension (employer)", sequence = 2, expenseAccountCode = "6020", liabilityAccountCode = "2310", tax = "Pension" }, Ct), HttpStatusCode.OK);
        Assert.Equal(4, (await Expect(await Maker.PostAsJsonAsync("/api/v1/hr/pay-items/kenya", accounts, Ct), HttpStatusCode.OK)).GetArrayLength());
        var withLevies = Slip(await Expect(await Maker.GetAsync("/api/v1/hr/payroll-runs/preview?period=2027-01-01&payDate=2027-01-28", Ct), HttpStatusCode.OK), "E1");
        Assert.Equal((3_300m, 1_800m, 1_800m, 50m), (Line(withLevies, "SHIF"), Line(withLevies, "AHL"), Line(withLevies, "AHL-ER"), Line(withLevies, "NITA")));

        await Expect(await Maker.PutAsJsonAsync("/api/v1/hr/employees/E1/tax-numbers", new { kraPin = "a012345678b", idNumber = "23456789", nssfNumber = "2001234567", shaNumber = "CR123" }, Ct), HttpStatusCode.OK);
        var returns = await Expect(await Maker.GetAsync("/api/v1/hr/payroll-returns/2026/12", Ct), HttpStatusCode.OK);
        Assert.Equal("2027-01-09", returns.GetProperty("dueOn").GetString());
        Assert.Equal([28_008.35m, 13_000m, 0m, 0m, 0m], returns.GetProperty("totals").EnumerateArray().Select(t => t.GetProperty("total").GetDecimal()));
        Assert.Equal("A012345678B", returns.GetProperty("lines")[0].GetProperty("numbers").GetProperty("kraPin").GetString());
        Assert.Equal(["WithoutHealth", "WithoutHousingLevy", "WithoutHealth", "WithoutHousingLevy", "NoKraPin", "NoIdNumber", "NoNssfNumber"], returns.GetProperty("problems").EnumerateArray().Select(p => p.GetProperty("problem").GetString()!));
        var card = await Expect(await Maker.GetAsync("/api/v1/hr/employees/E1/tax-card/2026", Ct), HttpStatusCode.OK);
        Assert.Equal(26_883.35m, Assert.Single(card.GetProperty("months").EnumerateArray()).GetProperty("incomeTax").GetDecimal());
        await Expect(await Maker.PostAsJsonAsync("/api/v1/tax/obligations/kenya-defaults", new { }, Ct), HttpStatusCode.OK);
        Assert.Equal(28_008.35m, (await Expect(await Maker.GetAsync("/api/v1/tax/returns/PAYE/2026/12/payroll-amount", Ct), HttpStatusCode.OK)).GetProperty("amount").GetDecimal());

        Assert.True(await SqlRefused($"UPDATE hr.payroll_runs SET net_total = 1 WHERE id = '{runId}'"));
        Assert.True(await SqlRefused("UPDATE hr.payslips SET net = 1"));
        Assert.True(await SqlRefused("UPDATE hr.payslip_lines SET amount = 1"));
        Assert.True(await SqlRefused("DELETE FROM hr.payroll_runs"));
        Assert.True(await SqlRefused("UPDATE hr.pay_item_rates SET rate = 1"));
        Assert.True(await SqlRefused("UPDATE hr.employees SET code = 'E9' WHERE code = 'E1'"));
        Assert.True(await SqlRefused("DELETE FROM hr.employees WHERE code = 'E3'"));
        Assert.False(await SqlRefused("UPDATE hr.employees SET job_title = 'Senior accountant' WHERE code = 'E1'"));
    }
}
