using Zen36.Modules.Ledger.Domain;

namespace Zen36.Modules.Ledger.Application.Dtos;

// Shapes match contracts/openapi.yaml exactly. Change the contract first.
public sealed record AccountDto(Guid Id, string Code, string Name, AccountType Type, bool IsActive);

public sealed record CreateAccountRequest(string Code, string Name, AccountType Type);
