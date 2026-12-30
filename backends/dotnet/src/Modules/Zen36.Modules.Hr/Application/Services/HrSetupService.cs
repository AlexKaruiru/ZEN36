using Zen36.Modules.Hr.Application.Dtos;
using Zen36.Modules.Hr.Application.Interfaces;
using Zen36.Modules.Hr.Domain;
using Zen36.Modules.Ledger.Contracts;
using Zen36.SharedKernel;

namespace Zen36.Modules.Hr.Application.Services;

/// <summary>Pay items (with dated rate versions) and employees. Changes are audited; they take effect on the next run.</summary>
// TODO(auth): salary and pay-item changes need their own permission (and maker-checker for banks) once roles exist.
public sealed class HrSetupService(IHrRepository store, IChartOfAccounts chart, IAccountList accountList, IHrUnitOfWork unitOfWork) : IHrSetupService
{
    public async Task<IReadOnlyList<PayAccountDto>> ListAccountsAsync(CancellationToken cancellationToken) =>
        (await accountList.ListActiveAsync(cancellationToken)).Select(a => new PayAccountDto(a.Code, a.Name, a.Type)).ToList();

    public async Task<IReadOnlyList<PayItemDto>> ListPayItemsAsync(CancellationToken cancellationToken) =>
        (await store.ListPayItemsAsync(cancellationToken)).Select(i => i.ToDto()).ToList();

    public async Task<Result<PayItemDto>> GetPayItemAsync(string code, CancellationToken cancellationToken) =>
        await store.GetPayItemAsync(Norm(code), false, cancellationToken) is { } i ? i.ToDto() : HrErrors.PayItemNotFound(Norm(code));

    public async Task<Result<PayItemDto>> CreatePayItemAsync(CreatePayItemRequest request, CancellationToken cancellationToken)
    {
        var created = PayItem.Create(
            request.Code, request.Name, request.Kind, request.Method, request.Basis, request.Taxable, request.ReducesTaxable, request.AppliesToAll, request.Sequence,
            request.ExpenseAccountCode, request.LiabilityAccountCode, request.ByDaysPaid, request.Tax);
        if (created.IsFailure)
        {
            return created.Error;
        }

        var item = created.Value;
        var accounts = await CheckAccountsAsync(item, cancellationToken);
        if (accounts.IsFailure)
        {
            return accounts.Error;
        }

        if (await store.GetPayItemAsync(item.Code, false, cancellationToken) is not null)
        {
            return HrErrors.PayItemExists(item.Code);
        }

        store.Add(item);
        return await unitOfWork.TrySaveChangesAsync(cancellationToken) ? item.ToDto() : HrErrors.PayItemExists(item.Code);
    }

    public async Task<Result<PayItemDto>> UpdatePayItemAsync(string code, UpdatePayItemRequest request, CancellationToken cancellationToken)
    {
        var item = await store.GetPayItemAsync(Norm(code), true, cancellationToken);
        if (item is null)
        {
            return HrErrors.PayItemNotFound(Norm(code));
        }

        var updated = item.Update(request.Name, request.Sequence, request.ExpenseAccountCode, request.LiabilityAccountCode, request.ByDaysPaid, request.Tax);
        var accounts = updated.IsFailure ? updated : await CheckAccountsAsync(item, cancellationToken);
        if (accounts.IsFailure)
        {
            return accounts.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return item.ToDto();
    }

    public Task<Result<PayItemDto>> AddPayItemRateAsync(string code, AddPayItemRateRequest request, CancellationToken cancellationToken) =>
        WithPayItemAsync(code, i => i.AddRate(request.EffectiveFrom, request.Rate, request.Cap, request.Relief, (request.Bands ?? []).Select(b => (b.From, b.Rate)).ToList(), request.Minimum, request.Amount), cancellationToken);

    /// <summary>
    /// Rates as published: PAYE bands and relief (KRA PAYE guide, from July 2023), NSSF year 4 (NSSF notice to employers, 6% of up to 108,000),
    /// SHIF 2.75% but at least 300 (SHA), housing levy 1.5% each (KRA), NITA 50 a head (KRA). Pension, health and levy lower the taxable pay
    /// since December 2024. A change in the law is a new rate from its date.
    /// </summary>
    // Not yet: NSSF before February 2026 (another limit each year), private pension on top of NSSF (tax free up to 30,000 together), declared reliefs.
    public async Task<Result<IReadOnlyList<PayItemDto>>> AddKenyanItemsAsync(AddKenyanItemsRequest request, CancellationToken cancellationToken)
    {
        (string Code, string Name, PayItemKind Kind, PayMethod Method, PayBasis Basis, bool BeforeTax, int Order, string Account, PayrollTax Tax, DateOnly From, decimal? Rate, decimal? Cap, decimal? Minimum, decimal? Amount)[] usual =
        [
            ("NSSF", "NSSF", PayItemKind.Deduction, PayMethod.Percent, PayBasis.Gross, true, 1, request.PensionAccountCode, PayrollTax.Pension, new(2026, 2, 1), 6m, 6480m, null, null),
            ("SHIF", "Health insurance (SHIF)", PayItemKind.Deduction, PayMethod.Percent, PayBasis.Gross, true, 2, request.HealthAccountCode, PayrollTax.Health, new(2024, 10, 1), 2.75m, null, 300m, null),
            ("AHL", "Housing levy", PayItemKind.Deduction, PayMethod.Percent, PayBasis.Gross, true, 3, request.HousingLevyAccountCode, PayrollTax.HousingLevy, new(2024, 3, 19), 1.5m, null, null, null),
            ("PAYE", "Income tax (PAYE)", PayItemKind.Deduction, PayMethod.Bands, PayBasis.Taxable, false, 1, request.IncomeTaxAccountCode, PayrollTax.IncomeTax, new(2023, 7, 1), null, null, null, null),
            ("NSSF-ER", "NSSF (employer)", PayItemKind.EmployerCost, PayMethod.Percent, PayBasis.Gross, false, 1, request.PensionAccountCode, PayrollTax.Pension, new(2026, 2, 1), 6m, 6480m, null, null),
            ("AHL-ER", "Housing levy (employer)", PayItemKind.EmployerCost, PayMethod.Percent, PayBasis.Gross, false, 2, request.HousingLevyAccountCode, PayrollTax.HousingLevy, new(2024, 3, 19), 1.5m, null, null, null),
            ("NITA", "Training levy (NITA)", PayItemKind.EmployerCost, PayMethod.Flat, PayBasis.Gross, false, 3, request.TrainingLevyAccountCode, PayrollTax.TrainingLevy, new(2024, 1, 1), null, null, null, 50m),
        ];
        (decimal, decimal)[] bands = [(0m, 10m), (24_000m, 25m), (32_333m, 30m), (500_000m, 32.5m), (800_000m, 35m)];
        var have = await store.ListPayItemsAsync(cancellationToken);
        var made = new List<PayItem>();
        foreach (var u in usual.Where(u => !have.Any(h => h.Tax == u.Tax && h.Kind == u.Kind)))
        {
            if (have.Any(h => h.Code == u.Code))
            {
                return HrErrors.PayItemNotMarked(u.Code);
            }

            var created = PayItem.Create(u.Code, u.Name, u.Kind, u.Method, u.Basis, false, u.BeforeTax, true, u.Order,
                u.Kind == PayItemKind.EmployerCost ? request.ExpenseAccountCode : null, u.Account, tax: u.Tax);
            var rated = created.IsFailure ? created.Error : created.Value.AddRate(u.From, u.Rate, u.Cap, u.Method == PayMethod.Bands ? 2400m : null, u.Method == PayMethod.Bands ? bands : [], u.Minimum, u.Amount);
            var accounts = rated.IsFailure ? rated : await CheckAccountsAsync(created.Value, cancellationToken);
            if (accounts.IsFailure)
            {
                return accounts.Error;
            }

            made.Add(created.Value);
        }

        made.ForEach(store.Add);
        return await unitOfWork.TrySaveChangesAsync(cancellationToken) ? made.Select(i => i.ToDto()).ToList() : HrErrors.Busy;
    }

    public Task<Result<PayItemDto>> SetPayItemActiveAsync(string code, bool active, CancellationToken cancellationToken) =>
        WithPayItemAsync(code, i =>
        {
            i.SetActive(active);
            return Result.Success();
        }, cancellationToken);

    public async Task<IReadOnlyList<EmployeeDto>> ListEmployeesAsync(CancellationToken cancellationToken) =>
        (await store.ListEmployeesAsync(cancellationToken)).Select(e => e.ToDto()).ToList();

    public async Task<Result<EmployeeDto>> GetEmployeeAsync(string code, CancellationToken cancellationToken) =>
        await store.GetEmployeeAsync(Norm(code), false, cancellationToken) is { } e ? e.ToDto() : HrErrors.EmployeeNotFound(Norm(code));

    public Task<Result<ImportResult>> ImportEmployeesAsync(ImportRequest<CreateEmployeeRequest> request, CancellationToken cancellationToken) =>
        RowImport.RunAsync(unitOfWork, request, CreateEmployeeAsync, cancellationToken);

    public async Task<Result<EmployeeDto>> CreateEmployeeAsync(CreateEmployeeRequest request, CancellationToken cancellationToken)
    {
        var created = Employee.Create(request.Code, request.Name, request.Department, request.JobTitle, request.HireDate, request.ExitDate, request.BasicSalary);
        if (created.IsFailure)
        {
            return created.Error;
        }

        if (await store.GetEmployeeAsync(created.Value.Code, false, cancellationToken) is not null)
        {
            return HrErrors.EmployeeExists(created.Value.Code);
        }

        store.Add(created.Value);
        return await unitOfWork.TrySaveChangesAsync(cancellationToken) ? created.Value.ToDto() : HrErrors.EmployeeExists(created.Value.Code);
    }

    public async Task<Result<EmployeeDto>> UpdateEmployeeAsync(string code, UpdateEmployeeRequest request, CancellationToken cancellationToken)
    {
        var employee = await store.GetEmployeeAsync(Norm(code), true, cancellationToken);
        if (employee is null)
        {
            return HrErrors.EmployeeNotFound(Norm(code));
        }

        var updated = employee.Update(request.Name, request.Department, request.JobTitle, request.ExitDate, request.BasicSalary, request.HireDate);
        if (updated.IsFailure)
        {
            return updated.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return employee.ToDto();
    }

    public Task<Result<EmployeeDto>> RehireAsync(string code, RehireRequest request, CancellationToken cancellationToken) => unitOfWork.InTransactionAsync<EmployeeDto>(async ct =>
    {
        if (await store.GetEmployeeAsync(Norm(code), true, ct) is not { } old)
        {
            return HrErrors.EmployeeNotFound(Norm(code));
        }

        var staff = await store.ListEmployeesAsync(ct);
        if (staff.FirstOrDefault(e => e.PreviousCode == old.Code) is { } back)
        {
            return HrErrors.AlreadyBack(back.Code);
        }

        var made = Employee.Rehire(old, request.Code, request.Department, request.JobTitle, request.HireDate, request.BasicSalary);
        if (made.IsFailure)
        {
            return made.Error;
        }

        if (staff.Any(e => e.Code == made.Value.Code))
        {
            return HrErrors.EmployeeExists(made.Value.Code);
        }

        await unitOfWork.SaveChangesAsync(ct); // the old record lets go of the user and phone first: each belongs to one
        store.Add(made.Value);
        return await unitOfWork.TrySaveChangesAsync(ct) ? made.Value.ToDto() : HrErrors.Busy;
    }, cancellationToken);

    public async Task<Result<EmployeeDto>> SetTaxNumbersAsync(string code, TaxNumbersDto request, CancellationToken cancellationToken)
    {
        if (await store.GetEmployeeAsync(Norm(code), true, cancellationToken) is not { } employee)
        {
            return HrErrors.EmployeeNotFound(Norm(code));
        }

        var set = employee.SetTaxNumbers(request.KraPin, request.IdNumber, request.NssfNumber, request.ShaNumber);
        if (set.IsFailure)
        {
            return set.Error;
        }

        // Somebody hired again has a new record with the same numbers: only those who have not left count.
        var others = (await store.ListEmployeesAsync(cancellationToken)).Where(e => e.Id != employee.Id && e.ExitDate is null);
        if (employee.ExitDate is null && others.Any(e => (e.KraPin is not null && e.KraPin == employee.KraPin) || (e.IdNumber is not null && e.IdNumber == employee.IdNumber)))
        {
            return HrErrors.TaxNumberTaken;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return employee.ToDto();
    }

    public async Task<Result<EmployeeDto>> SetEmployeePayItemsAsync(string code, SetEmployeePayItemsRequest request, CancellationToken cancellationToken)
    {
        var employee = await store.GetEmployeeAsync(Norm(code), true, cancellationToken);
        if (employee is null)
        {
            return HrErrors.EmployeeNotFound(Norm(code));
        }

        var items = (await store.ListPayItemsAsync(cancellationToken)).ToDictionary(i => i.Code);
        var chosen = new List<(PayItem, decimal?)>();
        foreach (var line in request.Items ?? [])
        {
            if (!items.TryGetValue(Norm(line.PayItemCode), out var item))
            {
                return HrErrors.PayItemNotFound(Norm(line.PayItemCode));
            }

            chosen.Add((item, line.Amount));
        }

        var set = employee.SetPayItems(chosen);
        if (set.IsFailure)
        {
            return set.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return employee.ToDto();
    }

    private Task<Result> CheckAccountsAsync(PayItem item, CancellationToken ct)
    {
        var wanted = new List<(string, string[])>();
        if (item.ExpenseAccountCode is { } expense)
        {
            wanted.Add((expense, ["Expense"]));
        }

        if (item.LiabilityAccountCode is { } liability)
        {
            wanted.Add((liability, ["Liability"]));
        }

        return CheckAccountsAsync(chart, wanted, ct);
    }

    internal static async Task<Result> CheckAccountsAsync(IChartOfAccounts chart, IReadOnlyList<(string Code, string[] Types)> wanted, CancellationToken ct)
    {
        if (wanted.Count == 0)
        {
            return Result.Success();
        }

        var found = (await chart.GetAsync(wanted.Select(w => w.Code).Distinct().ToList(), ct)).ToDictionary(a => a.Code);
        foreach (var (code, types) in wanted)
        {
            if (!found.TryGetValue(code, out var account))
            {
                return HrErrors.AccountNotFound(code);
            }

            if (!account.IsActive)
            {
                return HrErrors.AccountInactive(code);
            }

            if (!types.Contains(account.Type))
            {
                return HrErrors.AccountWrongType(code, string.Join(" or ", types));
            }
        }

        return Result.Success();
    }

    private async Task<Result<PayItemDto>> WithPayItemAsync(string code, Func<PayItem, Result> change, CancellationToken cancellationToken)
    {
        var item = await store.GetPayItemAsync(Norm(code), true, cancellationToken);
        if (item is null)
        {
            return HrErrors.PayItemNotFound(Norm(code));
        }

        var done = change(item);
        if (done.IsFailure)
        {
            return done.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return item.ToDto();
    }

    private static string Norm(string? code) => (code ?? string.Empty).Trim().ToUpperInvariant();
}
