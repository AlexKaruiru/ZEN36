using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Ledger.Application.Dtos;

// Shapes match contracts/openapi.yaml exactly. Change the contract first.
public sealed record CurrencyDto(Guid Id, string Code, string Name, int DecimalPlaces, bool IsBase, bool IsActive);

public sealed record CreateCurrencyRequest(string Code, string Name, int DecimalPlaces, bool IsBase);

public sealed record ExchangeRateDto(
    Guid Id,
    string CurrencyCode,
    DateOnly RateDate,
    decimal Rate,
    ApprovalStatus Status,
    string? VerifiedBy,
    DateTimeOffset? VerifiedAt,
    string? VerifierRemarks,
    string? ChangedBy);

public sealed record CreateExchangeRateRequest(string CurrencyCode, DateOnly RateDate, decimal Rate);

public sealed record CorrectExchangeRateRequest(decimal Rate);

public sealed record ConvertRequest(string CurrencyCode, decimal Amount, DateOnly Date);

public sealed record ConversionDto(string CurrencyCode, decimal Amount, string BaseCurrencyCode, decimal Rate, DateOnly? RateDate, decimal BaseAmount);
