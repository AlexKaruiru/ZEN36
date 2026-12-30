using Zen36.Modules.Hr.Domain;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Hr.Application.Dtos;

public sealed record ApprovalDecisionRequest(string? Remarks);

public sealed record CreatePayItemRequest(
    string Code, string Name, PayItemKind Kind, PayMethod Method, PayBasis Basis, bool Taxable, bool ReducesTaxable, bool AppliesToAll, int Sequence,
    string? ExpenseAccountCode, string? LiabilityAccountCode, bool ByDaysPaid = false, PayrollTax? Tax = null);

/// <summary>Where the Kenyan items are booked: what the employer pays on top, and what is owed to each authority.</summary>
public sealed record AddKenyanItemsRequest(
    string ExpenseAccountCode, string IncomeTaxAccountCode, string PensionAccountCode, string HealthAccountCode, string HousingLevyAccountCode, string TrainingLevyAccountCode);

/// <summary>How the item is worked out (kind, method, basis, tax) never changes; an account cannot be left out or added.</summary>
public sealed record UpdatePayItemRequest(string Name, int Sequence, string? ExpenseAccountCode, string? LiabilityAccountCode, bool ByDaysPaid = false, PayrollTax? Tax = null);

/// <summary>An active GL account to choose from, for users who may not see the ledger.</summary>
public sealed record PayAccountDto(string Code, string Name, string Type);

public sealed record BandRequest(decimal From, decimal Rate);

/// <summary>Percent items: Rate (and optional Cap). Bands items: Bands (first From = 0), optional Relief and Cap.</summary>
public sealed record AddPayItemRateRequest(DateOnly EffectiveFrom, decimal? Rate, decimal? Cap, decimal? Relief, IReadOnlyList<BandRequest>? Bands, decimal? Minimum = null, decimal? Amount = null);

public sealed record PayItemRateDto(DateOnly EffectiveFrom, decimal? Rate, decimal? Cap, decimal? Relief, IReadOnlyList<BandRequest> Bands, decimal? Minimum, decimal? Amount);

public sealed record PayItemDto(
    Guid Id, string Code, string Name, PayItemKind Kind, PayMethod Method, PayBasis Basis, bool Taxable, bool ReducesTaxable, bool AppliesToAll, int Sequence,
    string? ExpenseAccountCode, string? LiabilityAccountCode, bool ByDaysPaid, PayrollTax? Tax, bool IsActive, IReadOnlyList<PayItemRateDto> Rates);

public sealed record TaxNumbersDto(string? KraPin, string? IdNumber, string? NssfNumber, string? ShaNumber);

public sealed record CreateEmployeeRequest(string Code, string Name, string? Department, string? JobTitle, DateOnly HireDate, DateOnly? ExitDate, decimal BasicSalary);

public sealed record UpdateEmployeeRequest(string Name, string? Department, string? JobTitle, DateOnly? ExitDate, decimal BasicSalary, DateOnly? HireDate = null);

public sealed record EmployeePayItemRequest(string PayItemCode, decimal? Amount);

public sealed record SetEmployeePayItemsRequest(IReadOnlyList<EmployeePayItemRequest> Items);

public sealed record EmployeePayItemDto(string PayItemCode, decimal? Amount);

public sealed record EmployeeDto(
    Guid Id, string Code, string Name, string? Department, string? JobTitle, DateOnly HireDate, DateOnly? ExitDate, decimal BasicSalary, bool HasGivenNotice,
    TaxNumbersDto TaxNumbers, IReadOnlyList<EmployeePayItemDto> PayItems, string? PreviousCode);

public sealed record CreatePayrollRunRequest(DateOnly Period, DateOnly PayDate);

public sealed record PayslipLineDto(string PayItemCode, string PayItemName, PayItemKind Kind, decimal Amount);

public sealed record PayslipDto(
    string EmployeeCode, string EmployeeName, decimal Basic, decimal Gross, decimal Taxable, decimal Deductions, decimal EmployerCost, decimal Net,
    decimal? FullBasic, decimal WorkingDays, decimal NotEmployedDays, decimal UnpaidLeaveDays, decimal AbsentDays, decimal SuspendedDays, IReadOnlyList<PayslipLineDto> Lines);

/// <summary><c>DepartureId</c>: the final pay of one person. <c>Held</c>, in a preview: who is left out as their pay waits for clearance.</summary>
public sealed record PayrollRunDto(
    Guid Id, string Number, DateOnly Period, DateOnly PayDate, decimal GrossTotal, decimal DeductionsTotal, decimal EmployerCostTotal, decimal NetTotal,
    Guid? JournalId, string? PostingError, ApprovalStatus Status, string? VerifiedBy, DateTimeOffset? VerifiedAt, string? VerifierRemarks,
    string? ChangedBy, Guid? DepartureId, IReadOnlyList<string> Held, IReadOnlyList<PayslipDto> Payslips);

/// <summary>One employee's payslip with the run it belongs to.</summary>
public sealed record EmployeePayslipDto(Guid RunId, string RunNumber, DateOnly Period, DateOnly PayDate, Guid? JournalId, ApprovalStatus Status, PayslipDto Payslip);

internal static class HrMappings
{
    public static PayItemDto ToDto(this PayItem i) => new(
        i.Id, i.Code, i.Name, i.Kind, i.Method, i.Basis, i.Taxable, i.ReducesTaxable, i.AppliesToAll, i.Sequence, i.ExpenseAccountCode, i.LiabilityAccountCode, i.ByDaysPaid, i.Tax, i.IsActive,
        i.Rates.OrderBy(r => r.EffectiveFrom).Select(r => new PayItemRateDto(
            r.EffectiveFrom, r.Rate, r.Cap, r.Relief, r.Bands.OrderBy(b => b.LineNo).Select(b => new BandRequest(b.FromAmount, b.Rate)).ToList(), r.Minimum, r.Amount)).ToList());

    public static EmployeeDto ToDto(this Employee e) => new(
        e.Id, e.Code, e.Name, e.Department, e.JobTitle, e.HireDate, e.ExitDate, e.BasicSalary, e.HasGivenNotice,
        new(e.KraPin, e.IdNumber, e.NssfNumber, e.ShaNumber), e.PayItems.OrderBy(p => p.PayItemCode, StringComparer.Ordinal).Select(p => new EmployeePayItemDto(p.PayItemCode, p.Amount)).ToList(), e.PreviousCode);

    public static PayrollRunDto ToDto(this PayrollRun r, IReadOnlyList<string>? held = null) => new(
        r.Id, r.Number, r.Period, r.PayDate, r.GrossTotal, r.DeductionsTotal, r.EmployerCostTotal, r.NetTotal, r.JournalId, r.PostingError,
        r.Status, r.VerifiedBy, r.VerifiedAt, r.VerifierRemarks, r.Maker, r.DepartureId, held ?? [],
        r.Payslips.OrderBy(p => p.EmployeeCode, StringComparer.Ordinal).Select(ToDto).ToList());

    public static PayslipDto ToDto(this Payslip p) => new(
        p.EmployeeCode, p.EmployeeName, p.Basic, p.Gross, p.Taxable, p.Deductions, p.EmployerCost, p.Net, p.FullBasic, p.WorkingDays, p.NotEmployedDays, p.UnpaidLeaveDays, p.AbsentDays, p.SuspendedDays,
        p.Lines.OrderBy(l => l.LineNo).Select(l => new PayslipLineDto(l.PayItemCode, l.PayItemName, l.Kind, l.Amount)).ToList());
}
