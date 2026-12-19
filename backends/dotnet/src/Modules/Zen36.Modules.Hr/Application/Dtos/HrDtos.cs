using Zen36.Modules.Hr.Domain;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Hr.Application.Dtos;

public sealed record ApprovalDecisionRequest(string? Remarks);

public sealed record CreatePayItemRequest(
    string Code, string Name, PayItemKind Kind, PayMethod Method, PayBasis Basis, bool Taxable, bool ReducesTaxable, bool AppliesToAll, int Sequence,
    string? ExpenseAccountCode, string? LiabilityAccountCode);

public sealed record BandRequest(decimal From, decimal Rate);

/// <summary>Percent items: Rate (and optional Cap). Bands items: Bands (first From = 0), optional Relief and Cap.</summary>
public sealed record AddPayItemRateRequest(DateOnly EffectiveFrom, decimal? Rate, decimal? Cap, decimal? Relief, IReadOnlyList<BandRequest>? Bands);

public sealed record PayItemRateDto(DateOnly EffectiveFrom, decimal? Rate, decimal? Cap, decimal? Relief, IReadOnlyList<BandRequest> Bands);

public sealed record PayItemDto(
    Guid Id, string Code, string Name, PayItemKind Kind, PayMethod Method, PayBasis Basis, bool Taxable, bool ReducesTaxable, bool AppliesToAll, int Sequence,
    string? ExpenseAccountCode, string? LiabilityAccountCode, bool IsActive, IReadOnlyList<PayItemRateDto> Rates);

public sealed record CreateEmployeeRequest(string Code, string Name, string? Department, string? JobTitle, DateOnly HireDate, DateOnly? ExitDate, decimal BasicSalary);

public sealed record UpdateEmployeeRequest(string Name, string? Department, string? JobTitle, DateOnly? ExitDate, decimal BasicSalary);

public sealed record EmployeePayItemRequest(string PayItemCode, decimal? Amount);

public sealed record SetEmployeePayItemsRequest(IReadOnlyList<EmployeePayItemRequest> Items);

public sealed record EmployeePayItemDto(string PayItemCode, decimal? Amount);

public sealed record EmployeeDto(
    Guid Id, string Code, string Name, string? Department, string? JobTitle, DateOnly HireDate, DateOnly? ExitDate, decimal BasicSalary,
    IReadOnlyList<EmployeePayItemDto> PayItems);

public sealed record CreatePayrollRunRequest(DateOnly Period, DateOnly PayDate);

public sealed record PayslipLineDto(string PayItemCode, string PayItemName, PayItemKind Kind, decimal Amount);

public sealed record PayslipDto(
    string EmployeeCode, string EmployeeName, decimal Basic, decimal Gross, decimal Taxable, decimal Deductions, decimal EmployerCost, decimal Net,
    IReadOnlyList<PayslipLineDto> Lines);

public sealed record PayrollRunDto(
    Guid Id, string Number, DateOnly Period, DateOnly PayDate, decimal GrossTotal, decimal DeductionsTotal, decimal EmployerCostTotal, decimal NetTotal,
    Guid? JournalId, string? PostingError, ApprovalStatus Status, string? VerifiedBy, DateTimeOffset? VerifiedAt, string? VerifierRemarks,
    IReadOnlyList<PayslipDto> Payslips);

internal static class HrMappings
{
    public static PayItemDto ToDto(this PayItem i) => new(
        i.Id, i.Code, i.Name, i.Kind, i.Method, i.Basis, i.Taxable, i.ReducesTaxable, i.AppliesToAll, i.Sequence, i.ExpenseAccountCode, i.LiabilityAccountCode, i.IsActive,
        i.Rates.OrderBy(r => r.EffectiveFrom).Select(r => new PayItemRateDto(
            r.EffectiveFrom, r.Rate, r.Cap, r.Relief, r.Bands.OrderBy(b => b.LineNo).Select(b => new BandRequest(b.FromAmount, b.Rate)).ToList())).ToList());

    public static EmployeeDto ToDto(this Employee e) => new(
        e.Id, e.Code, e.Name, e.Department, e.JobTitle, e.HireDate, e.ExitDate, e.BasicSalary,
        e.PayItems.OrderBy(p => p.PayItemCode, StringComparer.Ordinal).Select(p => new EmployeePayItemDto(p.PayItemCode, p.Amount)).ToList());

    public static PayrollRunDto ToDto(this PayrollRun r) => new(
        r.Id, r.Number, r.Period, r.PayDate, r.GrossTotal, r.DeductionsTotal, r.EmployerCostTotal, r.NetTotal, r.JournalId, r.PostingError,
        r.Status, r.VerifiedBy, r.VerifiedAt, r.VerifierRemarks,
        r.Payslips.OrderBy(p => p.EmployeeCode, StringComparer.Ordinal).Select(p => new PayslipDto(
            p.EmployeeCode, p.EmployeeName, p.Basic, p.Gross, p.Taxable, p.Deductions, p.EmployerCost, p.Net,
            p.Lines.OrderBy(l => l.LineNo).Select(l => new PayslipLineDto(l.PayItemCode, l.PayItemName, l.Kind, l.Amount)).ToList())).ToList());
}
