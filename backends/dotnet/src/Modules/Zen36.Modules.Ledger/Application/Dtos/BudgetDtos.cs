using Zen36.Modules.Ledger.Domain;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Ledger.Application.Dtos;

// Shapes match contracts/openapi.yaml exactly. Change the contract first.

/// <summary>Give either Amounts (one per month) or Total (spread evenly, the last month takes the rounding rest).</summary>
public sealed record BudgetLineRequest(string AccountCode, IReadOnlyList<decimal>? Amounts, decimal? Total);

public sealed record CreateBudgetRequest(string Code, string Name, DateOnly StartMonth, int Months, IReadOnlyList<BudgetLineRequest> Lines);

public sealed record UpdateBudgetRequest(string Name, IReadOnlyList<BudgetLineRequest> Lines);

public sealed record BudgetLineDto(string AccountCode, IReadOnlyList<decimal> Amounts, decimal Total);

public sealed record BudgetDto(
    Guid Id,
    string Code,
    string Name,
    DateOnly StartMonth,
    int Months,
    DateOnly EndDate,
    decimal Total,
    ApprovalStatus Status,
    string? VerifiedBy,
    DateTimeOffset? VerifiedAt,
    string? VerifierRemarks,
    string? ChangedBy,
    IReadOnlyList<BudgetLineDto> Lines);

public sealed record BudgetVsActualRowDto(string AccountCode, string AccountName, AccountType AccountType, decimal Budget, decimal Actual, decimal Variance, decimal? UsedPercent);

public sealed record BudgetVsActualDto(string BudgetCode, ApprovalStatus Status, DateOnly From, DateOnly To, IReadOnlyList<BudgetVsActualRowDto> Rows);
