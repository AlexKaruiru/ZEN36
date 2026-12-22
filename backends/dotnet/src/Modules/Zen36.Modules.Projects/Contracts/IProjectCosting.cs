using Zen36.SharedKernel;

namespace Zen36.Modules.Projects.Contracts;

/// <summary>
/// For other modules (procurement bills, inventory issues, payroll) to book a cost to a project task. SourceKey is unique per
/// source document line: sending the same key twice records the cost once.
/// </summary>
public interface IProjectCosting
{
    Task<Result> RecordCostAsync(ProjectCostCommand command, CancellationToken cancellationToken);
}

/// <param name="Type">Material, Expense, Subcontract, Labour or Other.</param>
/// <param name="Source">Payables, Inventory, Payroll or Other.</param>
public sealed record ProjectCostCommand(string ProjectCode, string TaskCode, DateOnly Date, string Type, string Description, decimal Amount, bool Billable,
    string Source, string SourceKey);
