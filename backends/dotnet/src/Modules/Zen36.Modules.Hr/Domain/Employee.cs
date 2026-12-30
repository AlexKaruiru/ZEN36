using System.Text.RegularExpressions;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Hr.Domain;

/// <summary>A staff record with the monthly basic salary (base currency) and the non-statutory pay items assigned.</summary>
// Not yet: approval of salary changes (maker-checker), bank details, personal data encryption, org structure.
public sealed partial class Employee : AuditableEntity
{
    [GeneratedRegex(@"^\+[1-9][0-9]{7,14}$")]
    private static partial Regex PhonePattern();

    [GeneratedRegex("^[A-Z][0-9]{9}[A-Z]$")]
    private static partial Regex KraPinPattern();

    [GeneratedRegex("^[A-Z0-9/-]{1,20}$")]
    private static partial Regex NumberPattern();

    private readonly List<EmployeePayItem> _payItems = [];

    private Employee() { } // EF Core

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public string? Department { get; private set; }

    public string? JobTitle { get; private set; }

    public DateOnly HireDate { get; private set; }

    public DateOnly? ExitDate { get; private set; }

    public decimal BasicSalary { get; private set; }

    /// <summary>Who they sign in as: for their own leave and attendance.</summary>
    public string? UserName { get; private set; }

    /// <summary>"+254712345678": who a USSD call is from.</summary>
    public string? Phone { get; private set; }

    /// <summary>Their number on the fingerprint or face reader; without one the reader sends the staff number.</summary>
    public string? DeviceNumber { get; private set; }

    /// <summary>May clock in away from every work place, with their location.</summary>
    public bool MayWorkRemotely { get; private set; }

    /// <summary>The last day comes from a <see cref="Departure"/> and is changed there.</summary>
    public bool HasGivenNotice { get; private set; }

    /// <summary>They came back: the staff number they had before.</summary>
    public string? PreviousCode { get; private set; }

    /// <summary>For the PAYE return and the yearly tax card.</summary>
    public string? KraPin { get; private set; }

    /// <summary>National ID or passport.</summary>
    public string? IdNumber { get; private set; }

    public string? NssfNumber { get; private set; }

    public string? ShaNumber { get; private set; }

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

    /// <summary>
    /// Somebody who left comes back: a new record, as leave, attendance and pay start again. What tells who they are moves over; the old
    /// record keeps the tax numbers its payslips were made with.
    /// </summary>
    public static Result<Employee> Rehire(Employee old, string code, string? department, string? jobTitle, DateOnly hireDate, decimal basicSalary)
    {
        if (old.ExitDate is null || old.ExitDate >= hireDate)
        {
            return HrErrors.NotLeft;
        }

        var made = Create(code, old.Name, department, jobTitle, hireDate, null, basicSalary);
        if (made.IsSuccess)
        {
            var back = made.Value;
            (back.PreviousCode, back.KraPin, back.IdNumber, back.NssfNumber, back.ShaNumber) = (old.Code, old.KraPin, old.IdNumber, old.NssfNumber, old.ShaNumber);
            (back.UserName, back.Phone, back.DeviceNumber, back.MayWorkRemotely) = (old.UserName, old.Phone, old.DeviceNumber, old.MayWorkRemotely);
            (old.UserName, old.Phone, old.DeviceNumber) = (null, null, null);
        }

        return made;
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

        if (HasGivenNotice && exitDate != ExitDate)
        {
            return HrErrors.LastDayFromNotice;
        }

        Name = name.Trim();
        Department = string.IsNullOrWhiteSpace(department) ? null : department.Trim();
        JobTitle = string.IsNullOrWhiteSpace(jobTitle) ? null : jobTitle.Trim();
        HireDate = hired;
        ExitDate = exitDate;
        BasicSalary = basicSalary;
        return Result.Success();
    }

    /// <summary>Null: they stay after all.</summary>
    internal Result SetNotice(DateOnly? lastDay)
    {
        (HasGivenNotice, ExitDate) = (lastDay is not null, lastDay);
        return Result.Success();
    }

    /// <summary>How the clock and their own screens know them.</summary>
    public Result SetSignIn(string? userName, string? phone, string? deviceNumber, bool mayWorkRemotely)
    {
        static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
        var number = Clean(phone) is { } p ? string.Concat(p.Where(c => c is not (' ' or '-'))) : null;
        if (number is not null && !PhonePattern().IsMatch(number))
        {
            return HrErrors.PhoneInvalid;
        }

        if (Clean(userName)?.Length > 100 || (Clean(deviceNumber) is { } d && !PayItem.CodePattern().IsMatch(d.ToUpperInvariant())))
        {
            return HrErrors.CodeInvalid;
        }

        (UserName, Phone, DeviceNumber, MayWorkRemotely) = (Clean(userName)?.ToLowerInvariant(), number, Clean(deviceNumber)?.ToUpperInvariant(), mayWorkRemotely);
        return Result.Success();
    }

    /// <summary>How the authorities know them. Empty: not given yet.</summary>
    public Result SetTaxNumbers(string? kraPin, string? idNumber, string? nssfNumber, string? shaNumber)
    {
        static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim().ToUpperInvariant();
        var (pin, id, nssf, sha) = (Clean(kraPin), Clean(idNumber), Clean(nssfNumber), Clean(shaNumber));
        if ((pin is not null && !KraPinPattern().IsMatch(pin)) || new[] { id, nssf, sha }.Any(n => n is not null && !NumberPattern().IsMatch(n)))
        {
            return HrErrors.TaxNumbersInvalid;
        }

        (KraPin, IdNumber, NssfNumber, ShaNumber) = (pin, id, nssf, sha);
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
