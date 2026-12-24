using Zen36.Modules.Hr.Application.Dtos;
using Zen36.Modules.Hr.Domain;
using Zen36.SharedKernel;

namespace Zen36.Modules.Hr.Application.Interfaces;

public interface IHrRepository
{
    Task<IReadOnlyList<Employee>> ListEmployeesAsync(CancellationToken cancellationToken);

    Task<Employee?> GetEmployeeAsync(string code, bool track, CancellationToken cancellationToken);

    void Add(Employee employee);

    Task<IReadOnlyList<PayItem>> ListPayItemsAsync(CancellationToken cancellationToken);

    Task<PayItem?> GetPayItemAsync(string code, bool track, CancellationToken cancellationToken);

    void Add(PayItem item);

    Task<IReadOnlyList<PayrollRun>> ListRunsAsync(CancellationToken cancellationToken);

    /// <summary>Newest first, each with only this employee's payslip.</summary>
    Task<IReadOnlyList<PayrollRun>> ListRunsOfAsync(Guid employeeId, CancellationToken cancellationToken);

    Task<PayrollRun?> GetRunAsync(Guid id, bool track, CancellationToken cancellationToken);

    /// <summary>A run for the period that is pending or approved (rejected runs do not count).</summary>
    Task<bool> RunExistsAsync(DateOnly period, CancellationToken cancellationToken);

    void Add(PayrollRun run);
}

public interface IHrUnitOfWork
{
    Task SaveChangesAsync(CancellationToken cancellationToken);

    /// <summary>False on a unique-key race (the change is discarded).</summary>
    Task<bool> TrySaveChangesAsync(CancellationToken cancellationToken);

    Task<Result<T>> InTransactionAsync<T>(Func<CancellationToken, Task<Result<T>>> work, CancellationToken cancellationToken);

    /// <summary>Next number in a series; the counter row stays locked until the transaction ends.</summary>
    Task<long> NextNumberAsync(string series, CancellationToken cancellationToken);

    Task LockAsync<TEntity>(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
        where TEntity : class;
}

public interface IHrSetupService
{
    Task<IReadOnlyList<PayAccountDto>> ListAccountsAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<PayItemDto>> ListPayItemsAsync(CancellationToken cancellationToken);

    Task<Result<PayItemDto>> GetPayItemAsync(string code, CancellationToken cancellationToken);

    Task<Result<PayItemDto>> CreatePayItemAsync(CreatePayItemRequest request, CancellationToken cancellationToken);

    Task<Result<PayItemDto>> UpdatePayItemAsync(string code, UpdatePayItemRequest request, CancellationToken cancellationToken);

    Task<Result<PayItemDto>> AddPayItemRateAsync(string code, AddPayItemRateRequest request, CancellationToken cancellationToken);

    Task<Result<PayItemDto>> SetPayItemActiveAsync(string code, bool active, CancellationToken cancellationToken);

    Task<IReadOnlyList<EmployeeDto>> ListEmployeesAsync(CancellationToken cancellationToken);

    Task<Result<EmployeeDto>> GetEmployeeAsync(string code, CancellationToken cancellationToken);

    Task<Result<EmployeeDto>> CreateEmployeeAsync(CreateEmployeeRequest request, CancellationToken cancellationToken);

    Task<Result<EmployeeDto>> UpdateEmployeeAsync(string code, UpdateEmployeeRequest request, CancellationToken cancellationToken);

    Task<Result<EmployeeDto>> SetEmployeePayItemsAsync(string code, SetEmployeePayItemsRequest request, CancellationToken cancellationToken);
}

public interface IPayrollService
{
    Task<Result<IReadOnlyList<EmployeePayslipDto>>> ListPayslipsAsync(string employeeCode, CancellationToken cancellationToken);

    Task<Result<PayrollRunDto>> PreviewAsync(CreatePayrollRunRequest request, CancellationToken cancellationToken);

    Task<IReadOnlyList<PayrollRunDto>> ListAsync(CancellationToken cancellationToken);

    Task<Result<PayrollRunDto>> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<PayrollRunDto>> CreateAsync(CreatePayrollRunRequest request, CancellationToken cancellationToken);

    Task<Result<PayrollRunDto>> ApproveAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken);

    Task<Result<PayrollRunDto>> RejectAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken);

    Task<Result<PayrollRunDto>> PostAsync(Guid id, CancellationToken cancellationToken);
}
