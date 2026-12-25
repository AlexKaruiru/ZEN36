using Zen36.Modules.Ledger.Application.Interfaces;
using Zen36.Modules.Ledger.Contracts;
using Zen36.SharedKernel.Settings;

namespace Zen36.Modules.Ledger.Application.Services;

internal sealed class AccountSettingChoices(IAccountList accounts) : ISettingChoices
{
    public SettingKind Kind => SettingKind.Account;

    public async Task<IReadOnlyList<SettingChoice>> ListAsync(CancellationToken cancellationToken) =>
        [.. (await accounts.ListActiveAsync(cancellationToken)).Select(a => new SettingChoice(a.Code, a.Name, a.Type))];
}

internal sealed class CurrencySettingChoices(ICurrencyService currencies) : ISettingChoices
{
    public SettingKind Kind => SettingKind.Currency;

    public async Task<IReadOnlyList<SettingChoice>> ListAsync(CancellationToken cancellationToken) =>
        [.. (await currencies.ListAsync(cancellationToken)).Where(c => c.IsActive).Select(c => new SettingChoice(c.Code, c.Name))];
}
