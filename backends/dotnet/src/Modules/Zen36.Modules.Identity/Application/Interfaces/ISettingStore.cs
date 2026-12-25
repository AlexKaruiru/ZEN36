using Zen36.Modules.Identity.Domain;

namespace Zen36.Modules.Identity.Application.Interfaces;

public interface ISettingStore
{
    /// <summary>The last approved change of each key.</summary>
    Task<IReadOnlyList<SettingChange>> AppliedAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<SettingChange>> WaitingAsync(CancellationToken cancellationToken);

    Task<SettingChange?> GetAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Newest first.</summary>
    Task<IReadOnlyList<SettingChange>> HistoryAsync(string? key, int take, CancellationToken cancellationToken);

    void Add(SettingChange change);

    void Remove(SettingChange change);
}
