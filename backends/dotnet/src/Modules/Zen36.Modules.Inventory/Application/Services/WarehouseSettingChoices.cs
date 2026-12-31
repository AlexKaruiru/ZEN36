using Zen36.Modules.Inventory.Application.Interfaces;
using Zen36.SharedKernel.Settings;

namespace Zen36.Modules.Inventory.Application.Services;

internal sealed class WarehouseSettingChoices(IInventorySetupService setup) : ISettingChoices
{
    public SettingKind Kind => SettingKind.Warehouse;

    public async Task<IReadOnlyList<SettingChoice>> ListAsync(CancellationToken cancellationToken) =>
        [.. (await setup.ListWarehousesAsync(cancellationToken)).Where(w => w is { IsActive: true, IsTransit: false }).Select(w => new SettingChoice(w.Code, w.Name))];
}
