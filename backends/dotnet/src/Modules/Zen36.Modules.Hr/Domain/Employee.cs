using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Hr.Domain;

/// <summary>A staff record with the monthly basic salary (base currency) and the non-statutory pay items assigned.</summary>
// Not yet: approval of salary changes (maker-checker), bank details, personal data encryption, org structure.
public sealed class Employee : AuditableEntity
{
    private readonly List<EmployeePayItem> _payItems = [];

    private Employee() { } // EF Core

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public string? Department { get; private set; }

    public string? JobTitle { get; private set; }

    public DateOnly HireDate { get; private set; }

    public DateOnly? ExitDate { get; private set; }

    public decimal BasicSalary { get; private set; }

    public IReadOnlyList<EmployeePayItem> PayItems => _payItems;

    /// <summary>Employed on any day of the month starting <paramref name="period"/>.</summary>
    public bool IsActiveIn(DateOnly period) => HireDate <= period.AddMonths(1).AddDays(-1) && (ExitDate is null || ExitDate >= period);

    public static Result<Employee> Create(string code, string name, string? department, string? jobTitle, DateOnly hireDate, DateOnly? exitDate, decimal basicSalary)
    {
        var cleanCode = code?.Trim().ToUpperInvariant() ?? string.Empty;
        if (!PayItem.CodePattern().IsMatch(cleanCode))
        {
            return HrErrors.CodeInvalid;
        }

        var employee = new Employee { Code = cleanCode, HireDate = hireDate };
        var updated = employee.Update(name, department, jobTitle, exitDate, basicSalary);
        return updated.IsFailure ? updated.Error : employee;
    }

    /// <param name="hireDate">Only to correct it; null keeps the one on record.</param>
    public Result Update(string name, string? department, string? jobTitle, DateOnly? exitDate, decimal basicSalary, DateOnly? hireDate = null)
    {
        var hired = hireDate ?? HireDate;
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 200)
        {
            return HrErrors.CodeInvalid;
        }

        if (basicSalary < 0 || decimal.Round(basicSalary, 2) != basicSalary || department?.Trim().Length > 100 || jobTitle?.Trim().Length > 100 || exitDate < hired)
        {
            return HrErrors.EmployeeInvalid;
        }

        Name = name.Trim();
        Department = string.IsNullOrWhiteSpace(department) ? null : department.Trim();
        JobTitle = string.IsNullOrWhiteSpace(jobTitle) ? null : jobTitle.Trim();
        HireDate = hired;
        ExitDate = exitDate;
        BasicSalary = basicSalary;
        return Result.Success();
    }

    /// <summary>Replaces the assigned items. Fixed items carry the amount; Percent/Bands items none.</summary>
    public Result SetPayItems(IReadOnlyList<(PayItem Item, decimal? Amount)> items)
    {
        foreach (var (item, amount) in items)
        {
            var fixedOk = item.Method == PayMethod.Fixed ? amount is >= 0 && decimal.Round(amount.Value, 2) == amount : amount is null;
            if (!fixedOk || item.AppliesToAll || items.Count(i => i.Item.Code == item.Code) > 1)
            {
                return HrErrors.AssignmentInvalid(item.Code);
            }

            if (!item.IsActive)
            {
                return HrErrors.PayItemInactive(item.Code);
            }
        }

        _payItems.Clear();
        _payItems.AddRange(items.Select(i => new EmployeePayItem(Id, i.Item.Code, i.Amount)));
        return Result.Success();
    }
}

public sealed class EmployeePayItem : Entity
{
    private EmployeePayItem() { } // EF Core

    internal EmployeePayItem(Guid employeeId, string payItemCode, decimal? amount)
    {
        EmployeeId = employeeId;
        PayItemCode = payItemCode;
        Amount = amount;
    }

    public Guid EmployeeId { get; private set; }

    public string PayItemCode { get; private set; } = string.Empty;

    public decimal? Amount { get; private set; }
}
