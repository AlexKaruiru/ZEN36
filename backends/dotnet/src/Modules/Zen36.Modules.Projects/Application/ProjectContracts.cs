using Zen36.Modules.Projects.Domain;
using Zen36.SharedKernel;

namespace Zen36.Modules.Projects.Application;

public interface IProjectRepository
{
    Task<List<T>> ListAsync<T>(System.Linq.Expressions.Expression<Func<T, bool>>? where, CancellationToken cancellationToken)
        where T : Entity;

    void Add<T>(T entity)
        where T : Entity;

    void Remove<T>(T entity)
        where T : Entity;
}

public interface IProjectUnitOfWork
{
    Task SaveChangesAsync(CancellationToken cancellationToken);

    /// <summary>False on a unique-key violation (the change is dropped).</summary>
    Task<bool> TrySaveChangesAsync(CancellationToken cancellationToken);
}

public sealed record CreateProjectRequest(string Code, string Name, string Manager, BillingMethod Billing, DateOnly StartDate, DateOnly? EndDate = null,
    string? CustomerCode = null, decimal ContractValue = 0, string? IncomeAccountCode = null, string? TaxCode = null, string? Branch = null);

public sealed record UpdateProjectRequest(string Name, string Manager, BillingMethod Billing, DateOnly StartDate, DateOnly? EndDate = null,
    string? CustomerCode = null, decimal ContractValue = 0, string? IncomeAccountCode = null, string? TaxCode = null, string? Branch = null);

public sealed record TaskRequest(string Code, string Name, decimal BudgetHours = 0, decimal BudgetCost = 0);

public sealed record UpdateTaskRequest(string Name, decimal BudgetHours, decimal BudgetCost, bool Closed = false);

public sealed record MemberRequest(string UserName, decimal CostRate, decimal BillRate, string? Role = null);

public sealed record MilestoneRequest(string Name, DateOnly DueDate, decimal Amount);

public sealed record ProjectTaskDto(string Code, string Name, decimal BudgetHours, decimal BudgetCost, bool Closed, decimal Hours, decimal Cost);

public sealed record ProjectMemberDto(string UserName, string? Role, decimal CostRate, decimal BillRate);

public sealed record MilestoneDto(Guid Id, int Sequence, string Name, DateOnly DueDate, decimal Amount, MilestoneStatus Status, DateOnly? ReachedOn, string? InvoiceNumber);

public sealed record ProjectDto(string Code, string Name, string Manager, string? CustomerCode, string? Branch, BillingMethod Billing, decimal ContractValue,
    string? IncomeAccountCode, string? TaxCode, DateOnly StartDate, DateOnly? EndDate, ProjectStatus Status, decimal BudgetHours, decimal BudgetCost,
    decimal Hours, decimal Cost, decimal Billed, decimal Unbilled, IReadOnlyList<ProjectTaskDto> Tasks, IReadOnlyList<ProjectMemberDto> Members,
    IReadOnlyList<MilestoneDto> Milestones);

public sealed record ProjectSummaryDto(string Code, string Name, string Manager, string? CustomerCode, BillingMethod Billing, ProjectStatus Status);

/// <summary>Person defaults to the signed-in user; logging for someone else needs prj.time.approve.</summary>
public sealed record LogTimeRequest(string ProjectCode, string TaskCode, DateOnly Date, decimal Hours, string Description, bool Billable = true, string? Person = null);

public sealed record TimeEntryDto(Guid Id, string ProjectCode, string TaskCode, string Person, DateOnly Date, decimal Hours, string Description, bool Billable,
    decimal Cost, decimal Value, TimeStatus Status, string? ApprovedBy, string? RejectReason, string? InvoiceNumber);

public sealed record RejectTimeRequest(string Reason);

public sealed record CostRequest(string TaskCode, DateOnly Date, CostType Type, string Description, decimal Amount, bool Billable = true, decimal MarkupPercent = 0);

public sealed record ProjectCostDto(Guid Id, string TaskCode, DateOnly Date, CostType Type, string Description, decimal Amount, bool Billable, decimal BillAmount,
    CostSource Source, string? SourceKey, string? InvoiceNumber);

/// <summary>Bills approved billable time and billable costs dated up to UpTo (default today).</summary>
public sealed record BillProjectRequest(DateOnly? UpTo = null);

public sealed record ProjectInvoiceDto(int Sequence, string Reference, ProjectInvoiceKind Kind, string InvoiceNumber, decimal Amount, DateOnly InvoiceDate, DateOnly? UpTo);
