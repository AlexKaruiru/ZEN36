using Zen36.Modules.Hr.Domain;

namespace Zen36.Modules.Hr.Application.Dtos;

/// <summary>What one authority gets for a month.</summary>
public sealed record PayrollTaxTotalDto(PayrollTax Tax, decimal Employee, decimal Employer, decimal Total);

/// <summary>One employee on the month's returns. Tax charged is before the personal relief.</summary>
public sealed record PayrollReturnLineDto(
    string EmployeeCode, string EmployeeName, TaxNumbersDto Numbers, decimal Basic, decimal Gross, decimal Taxable, decimal TaxCharged, decimal Relief, decimal IncomeTax,
    decimal PensionEmployee, decimal PensionEmployer, decimal Health, decimal HousingLevyEmployee, decimal HousingLevyEmployer, decimal TrainingLevy);

public enum PayrollReturnProblem
{
    NoKraPin,
    NoIdNumber,
    NoNssfNumber,
    NoShaNumber,

    /// <summary>Paid, but nothing was deducted for a tax that everybody owes.</summary>
    WithoutPension,
    WithoutHealth,
    WithoutHousingLevy,

    /// <summary>No pay item is marked for this tax (<c>What</c>).</summary>
    TaxNotSetUp,

    /// <summary>A run (<c>What</c>) still waits for approval and is not counted.</summary>
    RunWaiting,

    /// <summary>A final pay (<c>What</c>) was approved after the return was due: a return already filed has to be amended.</summary>
    ApprovedLate,
}

/// <param name="What">The employee's name, the tax or the number of the run.</param>
public sealed record PayrollReturnProblemDto(PayrollReturnProblem Problem, string What);

public sealed record PayrollReturnsDto(
    DateOnly Period, DateOnly DueOn, IReadOnlyList<string> Runs, IReadOnlyList<PayrollTaxTotalDto> Totals, IReadOnlyList<PayrollReturnLineDto> Lines,
    IReadOnlyList<PayrollReturnProblemDto> Problems);

/// <summary>One month of the yearly tax card.</summary>
public sealed record TaxCardMonthDto(
    DateOnly Period, decimal Basic, decimal OtherPay, decimal Gross, decimal Pension, decimal Health, decimal HousingLevy, decimal OtherBeforeTax, decimal Taxable,
    decimal TaxCharged, decimal Relief, decimal IncomeTax);

public sealed record TaxCardDto(string EmployeeCode, string EmployeeName, string? KraPin, int Year, IReadOnlyList<TaxCardMonthDto> Months);
