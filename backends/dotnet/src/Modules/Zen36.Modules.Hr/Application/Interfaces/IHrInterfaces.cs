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

    /// <summary>All runs of a month that were not rejected, with their payslips.</summary>
    Task<IReadOnlyList<PayrollRun>> ListRunsForAsync(DateOnly period, CancellationToken cancellationToken);

    Task<PayrollRun?> GetRunAsync(Guid id, bool track, CancellationToken cancellationToken);

    /// <summary>A run for the period that is pending or approved (rejected runs do not count).</summary>
    Task<bool> RunExistsAsync(DateOnly period, CancellationToken cancellationToken);

    void Add(PayrollRun run);
}

/// <summary>Leave and attendance records, tracked: what is changed is saved by <see cref="IHrUnitOfWork"/>.</summary>
public interface IHrRecords
{
    Task<List<T>> ListAsync<T>(System.Linq.Expressions.Expression<Func<T, bool>>? where, CancellationToken cancellationToken)
        where T : Entity;

    void Add<T>(T entity)
        where T : Entity;

    void Remove<T>(T entity)
        where T : Entity;

    /// <summary>When each clocking device last sent something.</summary>
    Task<IReadOnlyDictionary<Guid, DateTimeOffset>> LastDeviceEventsAsync(CancellationToken cancellationToken);

    /// <summary>The first day anybody clocked in or was marked by HR; null when that never happened.</summary>
    Task<DateOnly?> FirstDayKeptAsync(CancellationToken cancellationToken);
}

/// <summary>Contract templates and signed copies.</summary>
public interface IContractFileStore : IFileStore;

public interface IHrUnitOfWork : IRowImportUnit
{
    Task SaveChangesAsync(CancellationToken cancellationToken);

    /// <summary>False on a unique-key race (the change is discarded).</summary>
    Task<bool> TrySaveChangesAsync(CancellationToken cancellationToken);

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

    /// <summary>The Kenyan statutory items this client does not have yet, with the rates in force.</summary>
    Task<Result<IReadOnlyList<PayItemDto>>> AddKenyanItemsAsync(AddKenyanItemsRequest request, CancellationToken cancellationToken);

    Task<Result<PayItemDto>> SetPayItemActiveAsync(string code, bool active, CancellationToken cancellationToken);

    Task<IReadOnlyList<EmployeeDto>> ListEmployeesAsync(CancellationToken cancellationToken);

    Task<Result<EmployeeDto>> GetEmployeeAsync(string code, CancellationToken cancellationToken);

    Task<Result<EmployeeDto>> CreateEmployeeAsync(CreateEmployeeRequest request, CancellationToken cancellationToken);

    Task<Result<ImportResult>> ImportEmployeesAsync(ImportRequest<CreateEmployeeRequest> request, CancellationToken cancellationToken);

    Task<Result<EmployeeDto>> UpdateEmployeeAsync(string code, UpdateEmployeeRequest request, CancellationToken cancellationToken);

    Task<Result<EmployeeDto>> RehireAsync(string code, RehireRequest request, CancellationToken cancellationToken);

    Task<Result<EmployeeDto>> SetTaxNumbersAsync(string code, TaxNumbersDto request, CancellationToken cancellationToken);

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

    /// <summary>One run per month held for somebody who left and is cleared (or stays after all).</summary>
    Task<Result<LeavingDto>> FinalPayAsync(Guid departureId, FinalPayRequest request, CancellationToken cancellationToken);

    Task<Result<PayrollRunDto>> PostAsync(Guid id, CancellationToken cancellationToken);
}
