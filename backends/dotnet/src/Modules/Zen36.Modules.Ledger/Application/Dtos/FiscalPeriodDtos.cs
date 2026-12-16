using Zen36.Modules.Ledger.Domain;

namespace Zen36.Modules.Ledger.Application.Dtos;

// Shapes match contracts/openapi.yaml exactly. Change the contract first.
public sealed record FiscalPeriodDto(Guid Id, string Code, DateOnly StartDate, DateOnly EndDate, FiscalPeriodStatus Status);

public sealed record CreateFiscalPeriodRequest(string Code, DateOnly StartDate, DateOnly EndDate);
