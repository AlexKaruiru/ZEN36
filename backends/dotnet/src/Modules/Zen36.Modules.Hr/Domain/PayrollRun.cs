using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Hr.Domain;

/// <summary>
/// One month's payroll (approval per policy "hr.payroll_run"). Payslips are calculated when the run is created and
/// never change; to correct, reject the run and create it again. Once approved it posts one journal:
/// Dr salaries (basic), Dr earning and employer-cost expense accounts; Cr deduction and employer-cost liabilities,
/// Cr net pay payable. A ledger refusal is kept in <see cref="PostingError"/> and POST /post retries.
/// </summary>
public sealed class PayrollRun : ApprovableEntity
{
    public const string RecordType = "hr.payroll_run";

    public const int PostingErrorMaxLength = 500;

    private readonly List<Payslip> _payslips = [];

    private PayrollRun() { } // EF Core

    public string Number { get; private set; } = string.Empty;

    /// <summary>First day of the month paid.</summary>
    public DateOnly Period { get; private set; }

    public DateOnly PayDate { get; private set; }

    /// <summary>The final pay of one person who left (<see cref="Departure"/>), not the month of everybody.</summary>
    public Guid? DepartureId { get; private set; }

    public decimal GrossTotal { get; private set; }

    public decimal DeductionsTotal { get; private set; }

    public decimal EmployerCostTotal { get; private set; }

    public decimal NetTotal { get; private set; }

    public Guid? JournalId { get; private set; }

    public string? PostingError { get; private set; }

    public bool IsPosted => JournalId is not null;

    public bool ReadyToPost => Status == ApprovalStatus.Approved && !IsPosted;

    public IReadOnlyList<Payslip> Payslips => _payslips;

    public static Result<PayrollRun> Create(string number, DateOnly period, DateOnly payDate, IReadOnlyList<Employee> employees, IReadOnlyList<PayItem> items, int decimals,
        Func<Employee, PayDays>? daysOf = null, (Guid DepartureId, IReadOnlyList<PayCharge> Charges)? final = null, bool limitCharges = false)
    {
        if (period.Day != 1 || payDate < period)
        {
            return HrErrors.PeriodInvalid;
        }

        var run = new PayrollRun { Number = number, Period = period, PayDate = payDate, DepartureId = final?.DepartureId };
        foreach (var employee in employees.Where(e => e.IsActiveIn(period)).OrderBy(e => e.Code, StringComparer.Ordinal))
        {
            var slip = PayrollCalculator.Calculate(run.Id, employee, items, period.AddMonths(1).AddDays(-1), decimals, daysOf?.Invoke(employee) ?? PayDays.All, final?.Charges ?? [], limitCharges);
            if (slip.IsFailure)
            {
                return slip.Error;
            }

            run._payslips.Add(slip.Value);
        }

        if (run._payslips.Count == 0)
        {
            return HrErrors.NoEmployees;
        }

        run.GrossTotal = run._payslips.Sum(p => p.Gross);
        run.DeductionsTotal = run._payslips.Sum(p => p.Deductions);
        run.EmployerCostTotal = run._payslips.Sum(p => p.EmployerCost);
        run.NetTotal = run._payslips.Sum(p => p.Net);
        return run;
    }

    /// <summary>Balanced journal lines, one per account and side.</summary>
    public IReadOnlyList<(string Account, decimal Debit, decimal Credit)> JournalLines(string salariesExpenseAccount, string netPayAccount)
    {
        var debits = new List<(string Account, decimal Amount)> { (salariesExpenseAccount, _payslips.Sum(p => p.Basic)) };
        var credits = new List<(string Account, decimal Amount)> { (netPayAccount, NetTotal) };
        foreach (var line in _payslips.SelectMany(p => p.Lines))
        {
            if (line.ExpenseAccountCode is not null)
            {
                debits.Add((line.ExpenseAccountCode, line.Amount));
            }

            if (line.LiabilityAccountCode is not null)
            {
                credits.Add((line.LiabilityAccountCode, line.Amount));
            }
        }

        return debits.GroupBy(d => d.Account).Select(g => (g.Key, g.Sum(x => x.Amount), 0m))
            .Concat(credits.GroupBy(c => c.Account).Select(g => (g.Key, 0m, g.Sum(x => x.Amount))))
            .Where(l => l.Item2 != 0 || l.Item3 != 0).ToList();
    }

    public Result MarkPosted(Guid journalId)
    {
        if (!ReadyToPost)
        {
            return HrErrors.NotPostable(Number);
        }

        JournalId = journalId;
        PostingError = null;
        return Result.Success();
    }

    public void MarkPostingFailed(string reason) =>
        PostingError = reason.Length > PostingErrorMaxLength ? reason[..PostingErrorMaxLength] : reason;
}

/// <summary>The working days of a month, and those of them that are not paid.</summary>
public sealed record PayDays(decimal Working, decimal NotEmployed, decimal UnpaidLeave, decimal Absent, decimal Suspended = 0)
{
    public static readonly PayDays All = new(0, 0, 0, 0);

    /// <summary>What part of a monthly amount is due.</summary>
    public decimal Share => Working == 0 ? 1 : Math.Max(0, Working - NotEmployed - UnpaidLeave - Absent - Suspended) / Working;
}

/// <summary>To take from a final pay: something not given back.</summary>
public sealed record PayCharge(string Name, decimal Amount, string AccountCode);

public sealed class Payslip : Entity
{
    private readonly List<PayslipLine> _lines = [];

    private Payslip() { } // EF Core

    internal Payslip(Guid runId, Employee employee, decimal basic, IEnumerable<PayslipLine> lines, decimal taxable, PayDays days)
    {
        if (days.Share < 1)
        {
            (FullBasic, WorkingDays, NotEmployedDays, UnpaidLeaveDays, AbsentDays, SuspendedDays) =
                (employee.BasicSalary, days.Working, days.NotEmployed, days.UnpaidLeave, days.Absent, days.Suspended);
        }

        RunId = runId;
        EmployeeId = employee.Id;
        EmployeeCode = employee.Code;
        EmployeeName = employee.Name;
        Basic = basic;
        Taxable = taxable;
        foreach (var line in lines)
        {
            line.PayslipId = Id;
            _lines.Add(line);
        }

        Gross = basic + _lines.Where(l => l.Kind == PayItemKind.Earning).Sum(l => l.Amount);
        Deductions = _lines.Where(l => l.Kind == PayItemKind.Deduction).Sum(l => l.Amount);
        EmployerCost = _lines.Where(l => l.Kind == PayItemKind.EmployerCost).Sum(l => l.Amount);
        Net = Gross - Deductions;
    }

    public Guid RunId { get; private set; }

    public Guid EmployeeId { get; private set; }

    public string EmployeeCode { get; private set; } = string.Empty;

    public string EmployeeName { get; private set; } = string.Empty;

    public decimal Basic { get; private set; }

    /// <summary>The basic salary of a whole month, where days were not paid; else null, and the days are 0.</summary>
    public decimal? FullBasic { get; private set; }

    public decimal WorkingDays { get; private set; }

    public decimal NotEmployedDays { get; private set; }

    public decimal UnpaidLeaveDays { get; private set; }

    public decimal AbsentDays { get; private set; }

    /// <summary>Whole days not paid: 10 days at half pay are 5.</summary>
    public decimal SuspendedDays { get; private set; }

    public decimal Gross { get; private set; }

    public decimal Taxable { get; private set; }

    public decimal Deductions { get; private set; }

    public decimal EmployerCost { get; private set; }

    public decimal Net { get; private set; }

    public IReadOnlyList<PayslipLine> Lines => _lines;
}

public sealed class PayslipLine : Entity
{
    /// <summary>For what was not given back; no pay item can have it (codes have no dot).</summary>
    public const string ChargeCode = "NOT.RETURNED";

    private PayslipLine() { } // EF Core

    internal PayslipLine(PayCharge charge, decimal amount)
    {
        PayItemCode = ChargeCode;
        PayItemName = charge.Name;
        Kind = PayItemKind.Deduction;
        Amount = amount;
        LiabilityAccountCode = charge.AccountCode;
    }

    internal PayslipLine(int lineNo, PayItem item, decimal amount)
    {
        LineNo = lineNo;
        PayItemCode = item.Code;
        PayItemName = item.Name;
        Kind = item.Kind;
        Amount = amount;
        ExpenseAccountCode = item.ExpenseAccountCode;
        LiabilityAccountCode = item.LiabilityAccountCode;
    }

    public Guid PayslipId { get; internal set; }

    public int LineNo { get; internal set; }

    public string PayItemCode { get; private set; } = string.Empty;

    public string PayItemName { get; private set; } = string.Empty;

    public PayItemKind Kind { get; private set; }

    public decimal Amount { get; private set; }

    public string? ExpenseAccountCode { get; private set; }

    public string? LiabilityAccountCode { get; private set; }
}

/// <summary>
/// One employee's month, in this order: basic → earnings (fixed or % of basic) → gross → items on Basic/Gross
/// (pre-tax deductions lower taxable pay) → taxable pay → items on Taxable (e.g. income tax bands less relief) → net.
/// Within a step, items go by Sequence then code. Amounts are rounded per item.
/// </summary>
// Days not paid (joined or left during the month, unpaid leave, absence) lower the basic salary first; see PayDays.
// Not yet: arrears, loans with balances, overtime from attendance, multi-currency pay.
public static class PayrollCalculator
{
    /// <summary>All deductions together may take at most two thirds of the wages (Kenya, Employment Act 2007 s. 19(3)).</summary>
    private static decimal MostToDeduct(decimal gross, int decimals) =>
        decimal.Round(gross * 2 / 3, decimals, MidpointRounding.ToZero);

    /// <param name="limitCharges">Charges stop at what may be deducted in all; the other deductions are never cut.</param>
    public static Result<Payslip> Calculate(Guid runId, Employee employee, IReadOnlyList<PayItem> items, DateOnly asOf, int decimals, PayDays? paid = null, IReadOnlyList<PayCharge>? charges = null,
        bool limitCharges = false)
    {
        var days = paid ?? PayDays.All;
        decimal Due(decimal month) => days.Share == 1 ? month : decimal.Round(month * days.Share, decimals, MidpointRounding.AwayFromZero);
        var assigned = employee.PayItems.ToDictionary(a => a.PayItemCode, a => a.Amount);
        var applying = items.Where(i => i.IsActive && (i.AppliesToAll || assigned.ContainsKey(i.Code)))
            .OrderBy(i => i.Kind == PayItemKind.Earning ? 0 : 1).ThenBy(i => i.Basis).ThenBy(i => i.Sequence).ThenBy(i => i.Code, StringComparer.Ordinal).ToList();

        var basic = Due(employee.BasicSalary);
        var gross = basic;
        var taxable = basic;
        var lines = new List<PayslipLine>();
        foreach (var item in applying)
        {
            var basis = item.Basis switch { PayBasis.Basic => basic, PayBasis.Gross => gross, _ => Math.Max(0, taxable) };
            var amount = Amount(item, assigned.GetValueOrDefault(item.Code), basis, asOf, decimals);
            if (amount.IsFailure)
            {
                return amount.Error;
            }

            var due = item.ByDaysPaid ? Due(amount.Value) : amount.Value;
            if (due == 0)
            {
                continue;
            }

            lines.Add(new PayslipLine(lines.Count + 1, item, due));
            if (item.Kind == PayItemKind.Earning)
            {
                gross += due;
                taxable += item.Taxable ? due : 0;
            }
            else if (item.ReducesTaxable)
            {
                taxable -= due;
            }
        }

        // Last, and never more than there is.
        var left = (limitCharges ? MostToDeduct(gross, decimals) : gross) - lines.Where(l => l.Kind == PayItemKind.Deduction).Sum(l => l.Amount);
        foreach (var charge in charges ?? [])
        {
            if (Math.Min(left, charge.Amount) is > 0 and var taken)
            {
                lines.Add(new PayslipLine(charge, taken));
                left -= taken;
            }
        }

        // Shown as earnings, then deductions, then employer costs (calculation order within each).
        var shown = lines.OrderBy(l => l.Kind).ToList();
        for (var i = 0; i < shown.Count; i++)
        {
            shown[i].LineNo = i + 1;
        }

        var slip = new Payslip(runId, employee, basic, shown, Math.Max(0, taxable), days);
        return slip.Net < 0 ? HrErrors.NegativeNet(employee.Code) : slip;
    }

    private static Result<decimal> Amount(PayItem item, decimal? fixedAmount, decimal basis, DateOnly asOf, int decimals)
    {
        if (item.Method == PayMethod.Fixed)
        {
            return fixedAmount ?? 0m;
        }

        var rate = item.RateOn(asOf);
        if (rate is null)
        {
            return HrErrors.NoRate(item.Code, asOf);
        }

        decimal raw;
        if (item.Method == PayMethod.Flat)
        {
            raw = basis > 0 ? rate.Amount!.Value : 0;
        }
        else if (item.Method == PayMethod.Percent)
        {
            raw = basis * rate.Rate!.Value / 100m;
            if (rate.Minimum is { } minimum)
            {
                raw = Math.Min(basis, Math.Max(raw, minimum)); // nothing on nothing, and never more than the pay
            }
        }
        else
        {
            raw = Math.Max(0, rate.OnBands(basis) - (rate.Relief ?? 0));
        }

        if (rate.Cap is { } cap)
        {
            raw = Math.Min(raw, cap);
        }

        return decimal.Round(raw, decimals, MidpointRounding.AwayFromZero);
    }
}
