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
            request.ExpenseAccountCode, request.LiabilityAccountCode, request.ByDaysPaid);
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

        var updated = item.Update(request.Name, request.Sequence, request.ExpenseAccountCode, request.LiabilityAccountCode, request.ByDaysPaid);
        var accounts = updated.IsFailure ? updated : await CheckAccountsAsync(item, cancellationToken);
        if (accounts.IsFailure)
        {
            return accounts.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return item.ToDto();
    }

    public Task<Result<PayItemDto>> AddPayItemRateAsync(string code, AddPayItemRateRequest request, CancellationToken cancellationToken) =>
        WithPayItemAsync(code, i => i.AddRate(request.EffectiveFrom, request.Rate, request.Cap, request.Relief, (request.Bands ?? []).Select(b => (b.From, b.Rate)).ToList()), cancellationToken);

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
