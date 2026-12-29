using Microsoft.Extensions.Options;
using Zen36.Modules.Hr.Application.Dtos;
using Zen36.Modules.Hr.Application.Interfaces;
using Zen36.Modules.Hr.Domain;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;
using Zen36.SharedKernel.Payroll;

namespace Zen36.Modules.Hr.Application.Services;

/// <summary>
/// What approved payroll owes the authorities (PAYE, NSSF, SHIF, housing levy, NITA), and the yearly tax card (P9). Read from the frozen
/// payslips; which tax a line is for comes from its pay item. Pay counts in the month it is for, also when it was paid later.
/// </summary>
// Not yet: the authorities' own upload files, arrears on their own sheet, non-residents (no relief), benefits in kind.
public sealed class PayrollReturnsService(IHrRepository store, IOptionsMonitor<HrOptions> options)
{
    /// <summary>All five are due by the 9th of the next month.</summary>
    private static DateOnly DueOn(DateOnly period) => period.AddMonths(1).AddDays(8);

    public async Task<Result<PayrollReturnsDto>> MonthAsync(int year, int month, CancellationToken ct)
    {
        if (year is < 2000 or > 9000 || month is < 1 or > 12)
        {
            return HrErrors.Invalid("Choose a year and a month.");
        }

        var period = new DateOnly(year, month, 1);
        var taxes = Taxes.Of(await store.ListPayItemsAsync(ct));
        var employees = (await store.ListEmployeesAsync(ct)).ToDictionary(e => e.Id);
        var runs = await store.ListRunsForAsync(period, ct);
        var counted = runs.Where(r => r.Status == ApprovalStatus.Approved).ToList();
        var lines = counted.SelectMany(r => r.Payslips).OrderBy(p => p.EmployeeCode, StringComparer.Ordinal).Select(p =>
        {
            var (charged, relief, tax) = taxes.IncomeTax(p, period);
            var e = employees[p.EmployeeId];
            return new PayrollReturnLineDto(
                p.EmployeeCode, p.EmployeeName, new(e.KraPin, e.IdNumber, e.NssfNumber, e.ShaNumber), p.Basic, p.Gross, p.Taxable, charged, relief, tax,
                taxes.Sum(p, PayrollTax.Pension, PayItemKind.Deduction), taxes.Sum(p, PayrollTax.Pension, PayItemKind.EmployerCost), taxes.Sum(p, PayrollTax.Health, PayItemKind.Deduction),
                taxes.Sum(p, PayrollTax.HousingLevy, PayItemKind.Deduction), taxes.Sum(p, PayrollTax.HousingLevy, PayItemKind.EmployerCost), taxes.Sum(p, PayrollTax.TrainingLevy, PayItemKind.EmployerCost));
        }).ToList();

        PayrollTaxTotalDto Total(PayrollTax tax, Func<PayrollReturnLineDto, decimal> employee, Func<PayrollReturnLineDto, decimal> employer) =>
            new(tax, lines.Sum(employee), lines.Sum(employer), lines.Sum(employee) + lines.Sum(employer));

        IReadOnlyList<PayrollTaxTotalDto> totals =
        [
            Total(PayrollTax.IncomeTax, l => l.IncomeTax, _ => 0), Total(PayrollTax.Pension, l => l.PensionEmployee, l => l.PensionEmployer), Total(PayrollTax.Health, l => l.Health, _ => 0),
            Total(PayrollTax.HousingLevy, l => l.HousingLevyEmployee, l => l.HousingLevyEmployer), Total(PayrollTax.TrainingLevy, _ => 0, l => l.TrainingLevy),
        ];
        return new PayrollReturnsDto(period, DueOn(period), [.. counted.Select(r => r.Number)], totals, lines, [.. Problems(period, taxes, runs, lines)]);
    }

    private IEnumerable<PayrollReturnProblemDto> Problems(DateOnly period, Taxes taxes, IReadOnlyList<PayrollRun> runs, IReadOnlyList<PayrollReturnLineDto> lines)
    {
        foreach (var run in runs)
        {
            if (run.Status != ApprovalStatus.Approved)
            {
                yield return new(PayrollReturnProblem.RunWaiting, run.Number);
            }
            else if (run.DepartureId is not null && run.VerifiedAt is { } at && DateOnly.FromDateTime(at.ToOffset(options.CurrentValue.UtcOffset).DateTime) > DueOn(period))
            {
                yield return new(PayrollReturnProblem.ApprovedLate, run.Number);
            }
        }

        foreach (var tax in Enum.GetValues<PayrollTax>().Where(t => !taxes.Has(t)))
        {
            yield return new(PayrollReturnProblem.TaxNotSetUp, tax.ToString());
        }

        foreach (var l in lines)
        {
            if (l.Gross > 0 && l.PensionEmployee == 0 && taxes.Has(PayrollTax.Pension))
            {
                yield return new(PayrollReturnProblem.WithoutPension, l.EmployeeName);
            }

            if (l.Gross > 0 && l.Health == 0 && taxes.Has(PayrollTax.Health))
            {
                yield return new(PayrollReturnProblem.WithoutHealth, l.EmployeeName);
            }

            if (l.Gross > 0 && l.HousingLevyEmployee == 0 && taxes.Has(PayrollTax.HousingLevy))
            {
                yield return new(PayrollReturnProblem.WithoutHousingLevy, l.EmployeeName);
            }

            if (l.Numbers.KraPin is null)
            {
                yield return new(PayrollReturnProblem.NoKraPin, l.EmployeeName);
            }

            if (l.Numbers.IdNumber is null)
            {
                yield return new(PayrollReturnProblem.NoIdNumber, l.EmployeeName);
            }

            if (l.Numbers.NssfNumber is null && l.PensionEmployee > 0)
            {
                yield return new(PayrollReturnProblem.NoNssfNumber, l.EmployeeName);
            }

            if (l.Numbers.ShaNumber is null && l.Health > 0)
            {
                yield return new(PayrollReturnProblem.NoShaNumber, l.EmployeeName);
            }
        }
    }

    public async Task<Result<TaxCardDto>> TaxCardAsync(string code, int year, CancellationToken ct)
    {
        code = (code ?? string.Empty).Trim().ToUpperInvariant();
        if (await store.GetEmployeeAsync(code, false, ct) is not { } employee)
        {
            return HrErrors.EmployeeNotFound(code);
        }

        var taxes = Taxes.Of(await store.ListPayItemsAsync(ct));
        var months = (await store.ListRunsOfAsync(employee.Id, ct)).Where(r => r.Status == ApprovalStatus.Approved && r.Period.Year == year).OrderBy(r => r.Period)
            .SelectMany(r => r.Payslips.Where(p => p.EmployeeId == employee.Id).Select(p =>
            {
                var (charged, relief, tax) = taxes.IncomeTax(p, r.Period);
                var (pension, health, levy) = (
                    taxes.Sum(p, PayrollTax.Pension, PayItemKind.Deduction), taxes.Sum(p, PayrollTax.Health, PayItemKind.Deduction), taxes.Sum(p, PayrollTax.HousingLevy, PayItemKind.Deduction));
                return new TaxCardMonthDto(r.Period, p.Basic, p.Gross - p.Basic, p.Gross, pension, health, levy, taxes.OtherBeforeTax(p), p.Taxable, charged, relief, tax);
            }));
        return new TaxCardDto(employee.Code, employee.Name, employee.KraPin, year, [.. months]);
    }

    /// <summary>What was owed for one tax, both shares; null when nothing is approved for the month or no item is for it.</summary>
    public async Task<decimal?> OwedAsync(PayrollTax tax, int year, int month, CancellationToken ct)
    {
        var taxes = Taxes.Of(await store.ListPayItemsAsync(ct));
        var slips = (await store.ListRunsForAsync(new(year, month, 1), ct)).Where(r => r.Status == ApprovalStatus.Approved).SelectMany(r => r.Payslips).ToList();
        return slips.Count == 0 || !taxes.Has(tax) ? null : slips.Sum(p => taxes.Sum(p, tax, PayItemKind.Deduction) + taxes.Sum(p, tax, PayItemKind.EmployerCost));
    }

    private sealed class Taxes(Dictionary<string, PayItem> items)
    {
        public static Taxes Of(IReadOnlyList<PayItem> items) => new(items.ToDictionary(i => i.Code));

        public bool Has(PayrollTax tax) => items.Values.Any(i => i.Tax == tax);

        public decimal Sum(Payslip slip, PayrollTax tax, PayItemKind kind) =>
            slip.Lines.Where(l => l.Kind == kind && items.GetValueOrDefault(l.PayItemCode)?.Tax == tax).Sum(l => l.Amount);

        public decimal OtherBeforeTax(Payslip slip) => slip.Lines.Where(l => l.Kind == PayItemKind.Deduction && items.GetValueOrDefault(l.PayItemCode) is
        {
            ReducesTaxable: true, Tax: not (PayrollTax.Pension or PayrollTax.Health or PayrollTax.HousingLevy)
        }).Sum(l => l.Amount);

        /// <summary>The tax on the bands in force then, what the relief took off, and what was deducted.</summary>
        public (decimal Charged, decimal Relief, decimal Tax) IncomeTax(Payslip slip, DateOnly period)
        {
            var paid = Sum(slip, PayrollTax.IncomeTax, PayItemKind.Deduction);
            var charged = items.Values.Where(i => i.Tax == PayrollTax.IncomeTax).Sum(i => i.RateOn(period.AddMonths(1).AddDays(-1))?.OnBands(slip.Taxable) ?? 0);
            charged = Math.Max(paid, decimal.Round(charged, 2, MidpointRounding.AwayFromZero));
            return (charged, charged - paid, paid);
        }
    }
}

/// <summary>For Tax, by the codes its monthly obligations have.</summary>
internal sealed class PayrollTaxSource(PayrollReturnsService returns) : IPayrollTaxSource
{
    public async Task<decimal?> OwedAsync(string code, int year, int month, CancellationToken cancellationToken)
    {
        PayrollTax? tax = code switch
        {
            "PAYE" => PayrollTax.IncomeTax, "NSSF" => PayrollTax.Pension, "SHIF" => PayrollTax.Health, "AHL" => PayrollTax.HousingLevy, "NITA" => PayrollTax.TrainingLevy, _ => null,
        };
        return tax is { } t ? await returns.OwedAsync(t, year, month, cancellationToken) : null;
    }
}
