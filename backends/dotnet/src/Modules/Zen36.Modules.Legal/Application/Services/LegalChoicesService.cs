using Microsoft.Extensions.Options;
using Zen36.Modules.Identity.Contracts;
using Zen36.Modules.Ledger.Contracts;
using Zen36.Modules.Legal.Application.Dtos;

namespace Zen36.Modules.Legal.Application.Services;

/// <summary>What the legal forms offer, for users who may see neither the ledger nor the user list.</summary>
public sealed class LegalChoicesService(ISupplierList suppliers, IAccountList accounts, ITaxCodeList taxCodes, IUserDirectory users, IOptionsMonitor<LegalOptions> options)
{
    public async Task<LegalChoicesDto> GetAsync(CancellationToken cancellationToken) => new(
        [.. (await users.ListActiveAsync(cancellationToken)).Select(u => new LegalChoiceDto(u.UserName, u.DisplayName))],
        [.. (await suppliers.ListActiveAsync(cancellationToken)).Select(s => new LegalChoiceDto(s.Code, s.Name))],
        [.. (await accounts.ListActiveAsync(cancellationToken)).Where(a => a.Type == "Expense").Select(a => new LegalChoiceDto(a.Code, a.Name))],
        [.. (await taxCodes.ListUsableAsync(cancellationToken)).Select(t => new LegalChoiceDto(t.Code, t.Name))],
        string.IsNullOrWhiteSpace(options.CurrentValue.FeesExpenseAccountCode) ? null : options.CurrentValue.FeesExpenseAccountCode.Trim(),
        options.CurrentValue.CurrencyCode);
}
