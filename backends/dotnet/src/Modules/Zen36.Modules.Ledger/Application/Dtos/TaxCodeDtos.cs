using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Ledger.Application.Dtos;

// Shapes match contracts/openapi.yaml exactly. Change the contract first.
public sealed record TaxCodeDto(
    Guid Id,
    string Code,
    string Name,
    decimal Rate,
    string? OutputAccountCode,
    string? InputAccountCode,
    bool IsActive,
    ApprovalStatus Status,
    string? VerifiedBy,
    DateTimeOffset? VerifiedAt,
    string? VerifierRemarks,
    string? ChangedBy);

public sealed record CreateTaxCodeRequest(string Code, string Name, decimal Rate, string? OutputAccountCode, string? InputAccountCode);

public sealed record UpdateTaxCodeRequest(string Name);

public sealed record CalculateTaxRequest(decimal Amount, bool Inclusive);

public sealed record TaxCalculationDto(string TaxCode, decimal Rate, decimal Net, decimal Tax, decimal Gross);
