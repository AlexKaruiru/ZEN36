using Microsoft.Extensions.Options;
using Zen36.Modules.Hr;
using Zen36.Modules.Hr.Application.Dtos;
using Zen36.Modules.Hr.Application.Interfaces;
using Zen36.Modules.Hr.Application.Services;
using Zen36.Modules.Hr.Domain;
using Zen36.Modules.Ledger.Contracts;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.UnitTests.Hr;

/// <summary>
/// Payroll with in-memory fakes: a worked month (allowance, capped pension before tax, banded tax less relief,
/// employer pension), rate versions by date, approval and posting. Real SQL and triggers need PostgreSQL (see TEST_LOG).
/// </summary>
public sealed class PayrollTests
{
    private static readonly DateOnly May = new(2027, 5, 1);

    private static CancellationToken Ct => CancellationToken.None;

    private readonly Store store = new();
    private readonly FakeLedger ledger = new();
    private readonly Policy policy = new() { Required = false };
    private readonly Options options = new();

    private HrSetupService Setup => new(store, ledger, ledger, store);

    private PayrollService Payroll => new(store, records, Attendance, Leaving, ledger, ledger, store, new User("payroll.officer"), new Clock(), policy, options);

    private readonly Records records = new();

    private readonly HrOptions rules = new();

    private LeaveService Leave => new(store, records, store, new WorkWeekService(records, store), new User("payroll.officer"), new Clock(), policy);

    private AttendanceService Attendance => new(store, records, store, new WorkWeekService(records, store), null!, Leave, new Clock(), new User("payroll.officer"), Microsoft.Extensions.Options.Options.Create(rules));

    private LeavingService Leaving => new(store, records, store, Leave, new Clock(), new User("payroll.officer"), options);

    private sealed class Records : IHrRecords
    {
        public List<Entity> All { get; } = [];

        public Task<List<T>> ListAsync<T>(System.Linq.Expressions.Expression<Func<T, bool>>? where, CancellationToken cancellationToken)
            where T : Entity => Task.FromResult(All.OfType<T>().Where(where?.Compile() ?? (_ => true)).ToList());

        public void Add<T>(T entity)
            where T : Entity => All.Add(entity);

        public void Remove<T>(T entity)
            where T : Entity => All.Remove(entity);

        public Task<IReadOnlyDictionary<Guid, DateTimeOffset>> LastDeviceEventsAsync(CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<DateOnly?> FirstDayKeptAsync(CancellationToken cancellationToken) => Task.FromResult<DateOnly?>(null);
    }

    [Theory]
    [InlineData(0, 0, 0, 50000, 10000)]
    [InlineData(5, 0, 0, 37500, 7500)] // started or left: 15 of 20 days
    [InlineData(0, 0.5, 1.5, 45000, 9000)] // unpaid leave and absence: 18 of 20
    [InlineData(5, 10, 10, 0, 0)] // never below nothing
    public void Days_not_paid_lower_the_basic_salary_and_what_goes_by_it(double notEmployed, double leave, double absent, double basic, double house)
    {
        PayItem[] items =
        [
            PayItem.Create("HOUSE", "House", PayItemKind.Earning, PayMethod.Fixed, PayBasis.Basic, true, false, false, 1, "6110", null, byDaysPaid: true).Value,
            PayItem.Create("BONUS", "Bonus", PayItemKind.Earning, PayMethod.Fixed, PayBasis.Basic, true, false, false, 2, "6110", null).Value,
        ];
        var asha = Employee.Create("E001", "Asha", null, null, new(2025, 3, 1), null, 50000m).Value;
        Assert.True(asha.SetPayItems([(items[0], 10000m), (items[1], 1000m)]).IsSuccess);
        var slip = PayrollCalculator.Calculate(Guid.NewGuid(), asha, items, new(2027, 5, 31), 2, new(20, (decimal)notEmployed, (decimal)leave, (decimal)absent),
            [new("Laptop", 45000m, "4900"), new("Phone", 20000m, "4900"), new("Badge", 500m, "4900")]).Value;
        Assert.Equal(((decimal)basic, (decimal)house), (slip.Basic, slip.Lines.Where(l => l.PayItemCode == "HOUSE").Sum(l => l.Amount)));
        Assert.Equal(basic == 50000 ? null : 50000m, slip.FullBasic);
        Assert.Equal((decimal)(basic + house) + 1000m, slip.Gross); // the bonus stays whole
        Assert.Equal(Math.Min(65500m, slip.Gross), slip.Deductions); // charges never take more than there is
        Assert.Equal(slip.Gross - slip.Deductions, slip.Net);
        Assert.False(PayItem.Create("X", "x", PayItemKind.Earning, PayMethod.Percent, PayBasis.Basic, true, false, false, 1, "6110", null, byDaysPaid: true).IsSuccess);
    }

    [Fact]
    public void Leaving_goes_from_notice_to_clearance()
    {
        var asha = Employee.Create("E001", "Asha", null, null, new(2025, 3, 1), null, 50000m).Value;
        Result<Departure> Notice(DateOnly on, DateOnly last, DateOnly? hold) => Departure.Create("LEA-1", asha, LeavingReason.Resigned, on, last, hold, null, [("ICT", "Laptop")]);
        Assert.True(Notice(new(2027, 5, 10), new(2027, 5, 9), null).IsFailure);
        Assert.True(Notice(new(2027, 5, 10), new(2027, 6, 15), new(2027, 4, 1)).IsFailure);
        Assert.True(Notice(new(2027, 5, 10), new(2027, 6, 15), new(2027, 7, 1)).IsFailure);
        var leaving = Notice(new(2027, 5, 10), new(2027, 6, 15), new(2027, 6, 1)).Value;
        Assert.Equal((false, true, true), (leaving.Holds(new(2027, 5, 1)), leaving.Holds(new(2027, 6, 1)), leaving.Holds(new(2027, 7, 1))));
        Assert.Equal(new DateOnly(2027, 6, 15), asha.ExitDate);
        Assert.Equal("hr.last_day_from_notice", asha.Update("Asha", null, null, null, 50000m).Error.Code);

        var (now, laptop) = (DateTimeOffset.UtcNow, leaving.Items[0].Id);
        Assert.Equal("hr.leaving_not_ready", leaving.Clear("hr", new(2027, 6, 16), now).Error.Code);
        Assert.True(leaving.Decide(laptop, ClearanceState.Charged, null, null, "ict", now).IsFailure);
        Assert.True(leaving.Decide(laptop, ClearanceState.Done, 5m, null, "ict", now).IsFailure);
        Assert.True(leaving.Decide(laptop, ClearanceState.Charged, 30000m, "Lost", "ict", now).IsSuccess);
        Assert.Equal("hr.leaving_not_ready", leaving.Clear("hr", new(2027, 6, 14), now).Error.Code); // still serving
        Assert.True(leaving.Clear("hr", new(2027, 6, 15), now).IsSuccess);
        Assert.True(leaving.Decide(laptop, ClearanceState.Done, null, null, "ict", now).IsFailure);
        Assert.True(leaving.Withdraw(asha, "Stays", "hr", now).IsFailure);
    }


    [Theory] // worked by hand from the published rates
    [InlineData(8000, 0, 480, 300, 120, 0, 480, 120)] // health is at least 300; tax 710.00 is less than the relief
    [InlineData(60000, 0, 3600, 1650, 900, 8538.35, 3600, 900)] // taxable 53,850: 2,400 + 2,083.25 + 6,455.10, less 2,400
    [InlineData(150000, 0, 6480, 4125, 2250, 33526.85, 6480, 2250)] // NSSF stops at 108,000; taxable 137,145
    [InlineData(1000000, 0, 6480, 27500, 15000, 292740.35, 6480, 15000)] // taxable 951,020: 2,400 + 2,083.25 + 140,300.10 + 97,500 + 52,857, less 2,400
    [InlineData(60000, 20, 0, 0, 0, 0, 0, 0)] // nothing paid: nothing owed, no training levy either
    public async Task Kenyan_deductions_follow_the_published_rates(double basic, double unpaid, double nssf, double shif, double levy, double paye, double nssfEmployer, double levyEmployer)
    {
        Ok(await Setup.AddKenyanItemsAsync(new("6120", "2200", "2210", "2210", "2210", "2210"), Ct));
        var asha = Employee.Create("E001", "Asha", null, null, new(2025, 3, 1), null, (decimal)basic).Value;
        var slip = PayrollCalculator.Calculate(Guid.NewGuid(), asha, store.Items, new(2026, 11, 30), 2, new(20, 0, (decimal)unpaid, 0)).Value;
        decimal Of(string code) => slip.Lines.Where(l => l.PayItemCode == code).Sum(l => l.Amount);
        Assert.Equal(new[] { nssf, shif, levy, paye, nssfEmployer, levyEmployer, unpaid > 0 ? 0 : 50 }.Select(n => Math.Round((decimal)n, 2)),
            new[] { "NSSF", "SHIF", "AHL", "PAYE", "NSSF-ER", "AHL-ER", "NITA" }.Select(Of));
    }

    [Fact]
    public async Task Kenyan_items_are_added_once_and_ask_which_tax_an_older_one_is_for()
    {
        await SeedAsync();
        AddKenyanItemsRequest request = new("6120", "2200", "2210", "2210", "2210", "2210");
        Assert.Equal("hr.pay_item_not_marked", (await Setup.AddKenyanItemsAsync(request, Ct)).Error.Code); // PAYE is there, unmarked
        Assert.Equal("hr.payroll_tax_invalid", (await Setup.UpdatePayItemAsync("PENSION", new("Pension", 1, null, "2210", Tax: PayrollTax.IncomeTax), Ct)).Error.Code);
        Ok(await Setup.UpdatePayItemAsync("PAYE", new("Income tax", 1, null, "2200", Tax: PayrollTax.IncomeTax), Ct));
        Ok(await Setup.UpdatePayItemAsync("PENSION", new("Pension", 1, null, "2210", Tax: PayrollTax.Pension), Ct));
        Assert.Equal("hr.account_wrong_type", (await Setup.AddKenyanItemsAsync(request with { HealthAccountCode = "6120" }, Ct)).Error.Code);
        Assert.Equal(["AHL", "AHL-ER", "NITA", "NSSF-ER", "SHIF"], Ok(await Setup.AddKenyanItemsAsync(request, Ct)).Select(i => i.Code).Order());
        Assert.Empty(Ok(await Setup.AddKenyanItemsAsync(request, Ct)));
    }

    [Fact]
    public void Charges_stop_at_two_thirds_of_the_pay_when_that_is_asked()
    {
        var loan = PayItem.Create("LOAN", "Loan", PayItemKind.Deduction, PayMethod.Fixed, PayBasis.Basic, false, false, false, 1, null, "2210").Value;
        var asha = Employee.Create("E001", "Asha", null, null, new(2025, 3, 1), null, 30000m).Value;
        decimal Taken(decimal owed, decimal lent, bool limit)
        {
            Assert.True(asha.SetPayItems([(loan, lent)]).IsSuccess);
            return PayrollCalculator.Calculate(Guid.NewGuid(), asha, [loan], new(2027, 5, 31), 2, null, [new("Laptop", owed, "4900")], limit).Value.Deductions;
        }

        Assert.Equal((20000m, 30000m, 9000m), (Taken(45000m, 5000m, true), Taken(45000m, 5000m, false), Taken(4000m, 5000m, true)));
        Assert.Equal(25000m, Taken(4000m, 25000m, true)); // what was agreed is never cut; only the charge is left out
    }

    [Fact]
    public async Task Rates_have_a_minimum_or_one_amount_only_where_that_fits()
    {
        await SeedAsync();
        Ok(await Setup.CreatePayItemAsync(new("HEAD", "Per head", PayItemKind.EmployerCost, PayMethod.Flat, PayBasis.Gross, false, false, true, 1, "6120", "2210"), Ct));
        async Task Refused(string code, decimal? rate, decimal? cap, decimal? minimum, decimal? amount) =>
            Assert.Equal("hr.rate_invalid", (await Setup.AddPayItemRateAsync(code, new(new(2028, 1, 1), rate, cap, null, null, minimum, amount), Ct)).Error.Code);
        await Refused("HEAD", null, null, null, null);
        await Refused("HEAD", 5m, null, null, 50m);
        await Refused("HEAD", null, null, 10m, 50m);
        await Refused("PENSION", 5m, 200m, 300m, null);
        await Refused("PENSION", 5m, null, null, 50m);
        Assert.Equal((300m, null), Ok(await Setup.AddPayItemRateAsync("PENSION", new(new(2028, 1, 1), 5m, 300m, null, null, 300m), Ct)).Rates.Select(r => (r.Minimum, r.Amount)).Last());
    }

    [Fact]
    public async Task Returns_and_tax_card_come_from_approved_payroll()
    {
        await SeedAsync();
        PayrollReturnsService returns = new(store, new Options());
        Ok(await Setup.UpdatePayItemAsync("PAYE", new("Income tax", 1, null, "2200", Tax: PayrollTax.IncomeTax), Ct));
        Ok(await Setup.UpdatePayItemAsync("PENSION", new("Pension", 1, null, "2210", Tax: PayrollTax.Pension), Ct));
        Ok(await Setup.UpdatePayItemAsync("ERPEN", new("Employer pension", 1, "6120", "2210", Tax: PayrollTax.Pension), Ct));
        Assert.Equal("hr.tax_numbers_invalid", (await Setup.SetTaxNumbersAsync("E001", new("A12", null, null, null), Ct)).Error.Code);
        Assert.Equal("A012345678B", Ok(await Setup.SetTaxNumbersAsync("e001", new(" a012345678b ", "23456789", "200123", ""), Ct)).TaxNumbers.KraPin);
        Assert.Equal("hr.tax_number_taken", (await Setup.SetTaxNumbersAsync("E002", new("A012345678B", null, null, null), Ct)).Error.Code);
        Ok(await Setup.SetTaxNumbersAsync("E002", new(null, null, null, null), Ct)); // the fake keeps what the refusal left
        Ok(await Setup.SetTaxNumbersAsync("E004", new("A012345678B", null, null, null), Ct)); // left: the same person may be back

        policy.Required = true;
        var run = Ok(await Payroll.CreateAsync(new(May, May), Ct));
        var waiting = Ok(await returns.MonthAsync(2027, 5, Ct));
        Assert.Empty(waiting.Lines);
        Assert.Contains(new(PayrollReturnProblem.RunWaiting, run.Number), waiting.Problems);
        Assert.Null(await returns.OwedAsync(PayrollTax.IncomeTax, 2027, 5, Ct));

        Ok(await Payroll.ApproveAsync(run.Id, null, Ct));
        var may = Ok(await returns.MonthAsync(2027, 5, Ct));
        Assert.Equal(new DateOnly(2027, 6, 9), may.DueOn);
        var asha = may.Lines[0];
        Assert.Equal((58920m, 12459.35m, 2400m, 10059.35m, 1080m, 1080m), (asha.Taxable, asha.TaxCharged, asha.Relief, asha.IncomeTax, asha.PensionEmployee, asha.PensionEmployer));
        Assert.Equal((1892m, 1892m, 0m), (may.Lines[1].TaxCharged, may.Lines[1].Relief, may.Lines[1].IncomeTax)); // relief never more than the tax
        Assert.Equal((2160m, 2160m, 4320m), may.Totals.Where(t => t.Tax == PayrollTax.Pension).Select(t => (t.Employee, t.Employer, t.Total)).Single());
        Assert.Equal((10059.35m, 4320m, null), (await returns.OwedAsync(PayrollTax.IncomeTax, 2027, 5, Ct), await returns.OwedAsync(PayrollTax.Pension, 2027, 5, Ct), await returns.OwedAsync(PayrollTax.Health, 2027, 5, Ct)));
        Assert.Equal(["Health", "HousingLevy", "TrainingLevy"], may.Problems.Where(p => p.Problem == PayrollReturnProblem.TaxNotSetUp).Select(p => p.What));
        Assert.Equal(["Brian Otieno"], may.Problems.Where(p => p.Problem == PayrollReturnProblem.NoKraPin).Select(p => p.What));

        Ok(await Setup.AddKenyanItemsAsync(new("6120", "2200", "2210", "2210", "2210", "2210"), Ct)); // from now on; May went without them
        var late = Ok(await returns.MonthAsync(2027, 5, Ct)).Problems;
        Assert.Equal(["Asha Mwangi", "Brian Otieno"], late.Where(p => p.Problem == PayrollReturnProblem.WithoutHealth).Select(p => p.What));
        Assert.Equal((2, 0, 0), (late.Count(p => p.Problem == PayrollReturnProblem.WithoutHousingLevy), late.Count(p => p.Problem == PayrollReturnProblem.WithoutPension), late.Count(p => p.Problem == PayrollReturnProblem.TaxNotSetUp)));

        var card = Assert.Single(Ok(await returns.TaxCardAsync("e001", 2027, Ct)).Months);
        Assert.Equal((50000m, 10000m, 60000m, 1080m, 0m, 58920m, 10059.35m), (card.Basic, card.OtherPay, card.Gross, card.Pension, card.OtherBeforeTax, card.Taxable, card.IncomeTax));
        Assert.Empty(Ok(await returns.TaxCardAsync("e001", 2026, Ct)).Months);
        Assert.True((await returns.TaxCardAsync("E999", 2027, Ct)).IsFailure);
        Assert.True((await returns.MonthAsync(2027, 13, Ct)).IsFailure);
    }

    private async Task SeedAsync()
    {
        Ok(await Setup.CreatePayItemAsync(new("HOUSE", "House allowance", PayItemKind.Earning, PayMethod.Fixed, PayBasis.Basic, true, false, false, 1, "6110", null), Ct));
        Ok(await Setup.CreatePayItemAsync(new("PENSION", "Pension", PayItemKind.Deduction, PayMethod.Percent, PayBasis.Gross, false, true, true, 1, null, "2210"), Ct));
        Ok(await Setup.CreatePayItemAsync(new("PAYE", "Income tax", PayItemKind.Deduction, PayMethod.Bands, PayBasis.Taxable, false, false, true, 1, null, "2200"), Ct));
        Ok(await Setup.CreatePayItemAsync(new("ERPEN", "Employer pension", PayItemKind.EmployerCost, PayMethod.Percent, PayBasis.Gross, false, false, true, 1, "6120", "2210"), Ct));
        Ok(await Setup.AddPayItemRateAsync("PENSION", new(new(2027, 1, 1), 6m, 1080m, null, null), Ct));
        Ok(await Setup.AddPayItemRateAsync("ERPEN", new(new(2027, 1, 1), 6m, 1080m, null, null), Ct));
        Ok(await Setup.AddPayItemRateAsync("PAYE", new(new(2027, 1, 1), null, null, 2400m, [new(0m, 10m), new(24000m, 25m), new(32333m, 30m)]), Ct));

        Ok(await Setup.CreateEmployeeAsync(new("E001", "Asha Mwangi", "Finance", "Accountant", new(2025, 3, 1), null, 50000m), Ct));
        Ok(await Setup.SetEmployeePayItemsAsync("E001", new([new("HOUSE", 10000m)]), Ct));
        Ok(await Setup.CreateEmployeeAsync(new("E002", "Brian Otieno", "Stores", "Clerk", new(2026, 1, 10), null, 20000m), Ct));
        Ok(await Setup.CreateEmployeeAsync(new("E003", "Joins June", null, null, new(2027, 6, 1), null, 30000m), Ct));
        Ok(await Setup.CreateEmployeeAsync(new("E004", "Left April", null, null, new(2024, 1, 1), new(2027, 4, 30), 30000m), Ct));
    }

    [Fact]
    public async Task Corrections_apply_to_the_next_run_and_leave_payslips_as_they_were()
    {
        await SeedAsync();
        var may = Ok(await Payroll.CreateAsync(new(May, new(2027, 5, 28)), Ct));

        Assert.Equal("Housing", Ok(await Setup.UpdatePayItemAsync("house", new("Housing", 5, "6120", null), Ct)).Name);
        Assert.Equal("hr.pay_item_setup_invalid", (await Setup.UpdatePayItemAsync("HOUSE", new("Housing", 5, "6120", "2210"), Ct)).Error.Code); // an earning has no liability
        Assert.Equal("hr.account_wrong_type", (await Setup.UpdatePayItemAsync("PENSION", new("Pension", 1, null, "6110"), Ct)).Error.Code);
        Assert.Equal(new DateOnly(2025, 4, 1), Ok(await Setup.UpdateEmployeeAsync("E001", new("Asha Mwangi", "Finance", null, null, 55000m, new(2025, 4, 1)), Ct)).HireDate);
        Assert.Equal(new DateOnly(2025, 4, 1), Ok(await Setup.UpdateEmployeeAsync("E001", new("Asha Mwangi", "Finance", null, null, 55000m), Ct)).HireDate); // not given: kept
        Assert.Equal("hr.employee_invalid", (await Setup.UpdateEmployeeAsync("E004", new("Left April", null, null, new(2027, 4, 30), 1m, new(2027, 5, 1)), Ct)).Error.Code);

        var june = Ok(await Payroll.CreateAsync(new(May.AddMonths(1), new(2027, 6, 28)), Ct));
        var slips = Ok(await Payroll.ListPayslipsAsync("e001", Ct));
        Assert.Equal([june.Number, may.Number], slips.Select(s => s.RunNumber));
        Assert.Equal([65000m, 60000m], slips.Select(s => s.Payslip.Gross));
        Assert.Equal(["Housing", "House allowance"], slips.Select(s => s.Payslip.Lines[0].PayItemName));
        Assert.Equal("hr.employee_not_found", (await Payroll.ListPayslipsAsync("E999", Ct)).Error.Code);
    }

    private static T Ok<T>(Result<T> result)
    {
        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Message : null);
        return result.Value;
    }

    [Fact]
    public async Task Worked_month_calculates_each_payslip_and_posts_one_balanced_journal()
    {
        await SeedAsync();

        var run = Ok(await Payroll.CreateAsync(new(May, new(2027, 5, 28)), Ct));

        Assert.Equal(["E001", "E002"], run.Payslips.Select(p => p.EmployeeCode)); // E003 joins in June, E004 left in April
        var asha = run.Payslips[0];
        Assert.Equal((60000m, 58920m, 11139.35m, 1080m, 48860.65m), (asha.Gross, asha.Taxable, asha.Deductions, asha.EmployerCost, asha.Net));
        Assert.Equal([("HOUSE", 10000m), ("PENSION", 1080m), ("PAYE", 10059.35m), ("ERPEN", 1080m)], asha.Lines.Select(l => (l.PayItemCode, l.Amount)));
        var brian = run.Payslips[1];
        Assert.Equal((20000m, 18920m, 1080m, 18920m), (brian.Gross, brian.Taxable, brian.Deductions, brian.Net)); // tax below relief: no PAYE line
        Assert.DoesNotContain(brian.Lines, l => l.PayItemCode == "PAYE");

        Assert.NotNull(run.JournalId);
        var journal = Assert.Single(ledger.Posted);
        Assert.Equal(new DateOnly(2027, 5, 31), journal.EntryDate);
        Assert.Equal($"hr:hr.payroll_run:{run.Id:N}", journal.IdempotencyKey);
        Assert.Equal(
            [("6100", 70000m, 0m), ("6110", 10000m, 0m), ("6120", 2160m, 0m), ("2300", 0m, 67780.65m), ("2210", 0m, 4320m), ("2200", 0m, 10059.35m)],
            journal.Lines.Select(l => (l.AccountCode, l.Debit, l.Credit)));
        Assert.Equal(journal.Lines.Sum(l => l.Debit), journal.Lines.Sum(l => l.Credit));
    }

    [Fact]
    public async Task A_new_rate_version_applies_from_its_date_only()
    {
        await SeedAsync();
        Ok(await Setup.AddPayItemRateAsync("PAYE", new(new(2027, 7, 1), null, null, 3000m, [new(0m, 10m), new(24000m, 25m), new(32333m, 30m)]), Ct));
        Assert.Equal("hr.rate_exists", (await Setup.AddPayItemRateAsync("PAYE", new(new(2027, 7, 1), null, null, 1m, [new(0m, 1m)]), Ct)).Error.Code);

        var may = Ok(await Payroll.PreviewAsync(new(May, May), Ct));
        var july = Ok(await Payroll.PreviewAsync(new(new(2027, 7, 1), new(2027, 7, 1)), Ct));

        Assert.Equal(10059.35m, may.Payslips[0].Lines.Single(l => l.PayItemCode == "PAYE").Amount);
        Assert.Equal(9459.35m, july.Payslips[0].Lines.Single(l => l.PayItemCode == "PAYE").Amount);
        Assert.Empty(store.Runs); // preview saves nothing
        Assert.Equal("hr.no_rate", (await Payroll.PreviewAsync(new(new(2026, 12, 1), new(2026, 12, 1)), Ct)).Error.Code);
    }

    [Fact]
    public async Task Pending_run_posts_on_approval_one_run_per_month_and_rejected_month_can_rerun()
    {
        await SeedAsync();
        policy.Required = true;

        var pending = Ok(await Payroll.CreateAsync(new(May, May), Ct));
        Assert.Null(pending.JournalId);
        Assert.Empty(ledger.Posted);
        Assert.Equal("hr.run_exists", (await Payroll.CreateAsync(new(May, May), Ct)).Error.Code);

        Ok(await Payroll.RejectAsync(pending.Id, new("Wrong allowance"), Ct));
        var again = Ok(await Payroll.CreateAsync(new(May, May), Ct));
        Assert.Equal("PAY-000002", again.Number);

        var approved = Ok(await Payroll.ApproveAsync(again.Id, null, Ct));
        Assert.NotNull(approved.JournalId);
        Assert.Single(ledger.Posted);
    }

    [Fact]
    public async Task Ledger_refusal_is_kept_and_post_retries_with_the_same_key()
    {
        await SeedAsync();
        ledger.Refuse = "Period 2027-05 is closed.";

        var run = Ok(await Payroll.CreateAsync(new(May, May), Ct));

        Assert.Equal("Period 2027-05 is closed.", run.PostingError);
        Assert.Equal("hr.posting_failed", (await Payroll.PostAsync(run.Id, Ct)).Error.Code);

        ledger.Refuse = null;
        var posted = Ok(await Payroll.PostAsync(run.Id, Ct));

        Assert.NotNull(posted.JournalId);
        Assert.Null(posted.PostingError);
        Assert.Single(ledger.Posted.Select(p => p.IdempotencyKey).Distinct());
        Assert.Equal("hr.not_postable", (await Payroll.PostAsync(run.Id, Ct)).Error.Code);
    }

    [Fact]
    public async Task Setup_rules_and_payroll_refusals()
    {
        await SeedAsync();

        Assert.Equal("hr.pay_item_setup_invalid", (await Setup.CreatePayItemAsync(new("TAXBAND", "x", PayItemKind.Earning, PayMethod.Bands, PayBasis.Basic, true, false, false, 1, "6110", null), Ct)).Error.Code);
        Assert.Equal("hr.pay_item_setup_invalid", (await Setup.CreatePayItemAsync(new("LOOP", "x", PayItemKind.Deduction, PayMethod.Percent, PayBasis.Taxable, false, true, true, 1, null, "2210"), Ct)).Error.Code);
        Assert.Equal("hr.account_wrong_type", (await Setup.CreatePayItemAsync(new("LOAN", "Loan", PayItemKind.Deduction, PayMethod.Fixed, PayBasis.Basic, false, false, false, 1, null, "6110"), Ct)).Error.Code);
        Assert.Equal("hr.pay_item_exists", (await Setup.CreatePayItemAsync(new("HOUSE", "Again", PayItemKind.Earning, PayMethod.Fixed, PayBasis.Basic, true, false, false, 1, "6110", null), Ct)).Error.Code);
        Assert.Equal("hr.rate_invalid", (await Setup.AddPayItemRateAsync("PAYE", new(new(2028, 1, 1), null, null, null, [new(100m, 10m)]), Ct)).Error.Code);
        Assert.Equal("hr.assignment_invalid", (await Setup.SetEmployeePayItemsAsync("E002", new([new("HOUSE", null)]), Ct)).Error.Code);
        Assert.Equal("hr.assignment_invalid", (await Setup.SetEmployeePayItemsAsync("E002", new([new("PAYE", null)]), Ct)).Error.Code); // applies to all already
        Assert.Equal("hr.employee_exists", (await Setup.CreateEmployeeAsync(new("e001", "Dup", null, null, May, null, 1m), Ct)).Error.Code);

        Ok(await Setup.CreatePayItemAsync(new("LOAN", "Staff loan", PayItemKind.Deduction, PayMethod.Fixed, PayBasis.Basic, false, false, false, 1, null, "2250"), Ct));
        Ok(await Setup.SetEmployeePayItemsAsync("E002", new([new("LOAN", 25000m)]), Ct));
        Assert.Equal("hr.negative_net", (await Payroll.PreviewAsync(new(May, May), Ct)).Error.Code);

        Assert.Equal("hr.period_invalid", (await Payroll.PreviewAsync(new(new(2027, 5, 2), May), Ct)).Error.Code);
        options.CurrentValue.NetPayAccountCode = "";
        Assert.Equal(HrErrors.PayrollAccountsNotSet, (await Payroll.CreateAsync(new(May, May), Ct)).Error);
    }

    private sealed class FakeLedger : IPostingService, IChartOfAccounts, IAccountList
    {
        public Task<IReadOnlyList<LedgerAccountInfo>> ListActiveAsync(CancellationToken cancellationToken) => throw new NotSupportedException();

        public string? Refuse { get; set; }

        public List<PostJournalCommand> Posted { get; } = [];

        public Task<Result<PostedJournal>> PostAsync(PostJournalCommand command, CancellationToken cancellationToken)
        {
            if (Refuse is not null)
            {
                return Task.FromResult<Result<PostedJournal>>(Error.Rule("ledger.period_closed", Refuse));
            }

            Posted.Add(command);
            return Task.FromResult<Result<PostedJournal>>(new PostedJournal(Guid.CreateVersion7(), Posted.Count));
        }

        public Task<Result<PostedJournal>> PostByRuleAsync(PostByRuleCommand command, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<IReadOnlyList<LedgerAccountInfo>> GetAsync(IReadOnlyCollection<string> codes, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<LedgerAccountInfo>>(codes.Select(c => new LedgerAccountInfo(c, c, c[0] == '6' ? "Expense" : "Liability", true)).ToList());
    }

    private sealed class Store : IHrRepository, IHrUnitOfWork
    {
        private readonly Dictionary<string, long> counters = [];

        public List<Employee> Employees { get; } = [];

        public List<PayItem> Items { get; } = [];

        public List<PayrollRun> Runs { get; } = [];

        public Task<IReadOnlyList<Employee>> ListEmployeesAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<Employee>>(Employees);

        public Task<Employee?> GetEmployeeAsync(string code, bool track, CancellationToken cancellationToken) => Task.FromResult(Employees.SingleOrDefault(e => e.Code == code));

        public void Add(Employee employee) => Employees.Add(employee);

        public Task<IReadOnlyList<PayItem>> ListPayItemsAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<PayItem>>(Items);

        public Task<PayItem?> GetPayItemAsync(string code, bool track, CancellationToken cancellationToken) => Task.FromResult(Items.SingleOrDefault(i => i.Code == code));

        public void Add(PayItem item) => Items.Add(item);

        public Task<IReadOnlyList<PayrollRun>> ListRunsAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<PayrollRun>>(Runs);

        public Task<IReadOnlyList<PayrollRun>> ListRunsOfAsync(Guid employeeId, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<PayrollRun>>(Runs.Where(r => r.Payslips.Any(p => p.EmployeeId == employeeId)).OrderByDescending(r => r.Period).ToList());

        public Task<IReadOnlyList<PayrollRun>> ListRunsForAsync(DateOnly period, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<PayrollRun>>(Runs.Where(r => r.Period == period && r.Status != ApprovalStatus.Rejected).ToList());

        public Task<PayrollRun?> GetRunAsync(Guid id, bool track, CancellationToken cancellationToken) => Task.FromResult(Runs.SingleOrDefault(r => r.Id == id));

        public Task<bool> RunExistsAsync(DateOnly period, CancellationToken cancellationToken) =>
            Task.FromResult(Runs.Any(r => r.Period == period && r.Status != ApprovalStatus.Rejected));

        public void Add(PayrollRun run) => Runs.Add(run);

        public Task SaveChangesAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public Task<bool> TrySaveChangesAsync(CancellationToken cancellationToken) => Task.FromResult(true);

        public async Task<Result<T>> InTransactionAsync<T>(Func<CancellationToken, Task<Result<T>>> work, CancellationToken cancellationToken)
        {
            var saved = new Dictionary<string, long>(counters); // a failed transaction rolls back the counter and new runs
            var runs = Runs.Count;
            var result = await work(cancellationToken);
            if (result.IsFailure)
            {
                Runs.RemoveRange(runs, Runs.Count - runs);
                counters.Clear();
                foreach (var (key, value) in saved)
                {
                    counters[key] = value;
                }
            }

            return result;
        }

        public Task<long> NextNumberAsync(string series, CancellationToken cancellationToken)
        {
            counters[series] = counters.GetValueOrDefault(series) + 1;
            return Task.FromResult(counters[series]);
        }

        public Task LockAsync<TEntity>(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
            where TEntity : class => Task.CompletedTask;
    }

    private sealed class Policy : IApprovalPolicy
    {
        public bool Required { get; set; }

        public bool IsRequired(string recordType) => Required;
    }

    private sealed class User(string name) : ICurrentUser
    {
        public string? UserName => name;

        public bool HasPermission(string permission) => true;
    }

    private sealed class Clock : IClock
    {
        public DateTimeOffset UtcNow => new(2027, 5, 28, 9, 0, 0, TimeSpan.Zero);
    }

    private sealed class Options : IOptionsMonitor<HrOptions>
    {
        public HrOptions CurrentValue { get; } = new() { SalariesExpenseAccountCode = "6100", NetPayAccountCode = "2300" };

        public HrOptions Get(string? name) => CurrentValue;

        public IDisposable? OnChange(Action<HrOptions, string?> listener) => null;
    }
}
