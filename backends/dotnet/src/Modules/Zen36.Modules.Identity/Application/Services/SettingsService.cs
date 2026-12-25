using System.Globalization;
using Microsoft.Extensions.Configuration;
using Zen36.Infrastructure.Common.Modularity;
using Zen36.Modules.Identity.Application.Interfaces;
using Zen36.Modules.Identity.Domain;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;
using Zen36.SharedKernel.Settings;

namespace Zen36.Modules.Identity.Application.Services;

/// <param name="Value">What applies now; null = not set. Flags are "true" or "false".</param>
/// <param name="FileValue">What the settings file says: "back to standard" returns to it.</param>
/// <param name="Choices">For Choice the values, for Account the account types that fit.</param>
public sealed record SettingDto(string Key, string Module, SettingKind Kind, string? Value, string? FileValue, bool IsChanged, int? Min, int? Max, IReadOnlyList<string> Choices,
    bool Required, string? ChangedBy, DateTimeOffset? ChangedAt, SettingChangeDto? Waiting);

/// <param name="NewValue">Null = back to what the settings file says.</param>
public sealed record SettingChangeDto(Guid Id, string Key, string? OldValue, string? NewValue, ApprovalStatus Status, string? Maker, DateTimeOffset CreatedAt, string? VerifiedBy,
    DateTimeOffset? VerifiedAt, string? Remarks);

/// <param name="NeedsApproval">A change by this user waits for a second person.</param>
public sealed record SettingsDto(IReadOnlyList<SettingDto> Settings, bool NeedsApproval, IReadOnlyList<SettingChoice> Accounts, IReadOnlyList<SettingChoice> Currencies,
    IReadOnlyList<SettingChoice> Warehouses);

/// <param name="Value">Null = back to what the settings file says; empty = leave it empty, where that is allowed.</param>
public sealed record SettingValue(string Key, string? Value);

public sealed record ChangeSettingsRequest(IReadOnlyList<SettingValue>? Changes);

/// <summary>The settings the switched-on modules let a client change: what applies, entering changes, approving them.</summary>
public sealed class SettingsService(ISettingStore store, IIdentityUnitOfWork unitOfWork, ICurrentUser currentUser, IClock clock, IApprovalPolicy approvals, ModuleRegistry registry,
    IConfiguration configuration, SettingOverrides overrides, SettingsLoader loader, IEnumerable<ISettingChoices> choices)
{
    private const int HistoryRows = 200;

    private readonly Dictionary<SettingKind, IReadOnlyList<SettingChoice>> _lists = [];

    public async Task<SettingsDto> GetAsync(CancellationToken cancellationToken)
    {
        var applied = (await store.AppliedAsync(cancellationToken)).ToDictionary(c => c.Key);
        var waiting = (await store.WaitingAsync(cancellationToken)).ToDictionary(c => c.Key);
        var settings = registry.Enabled.SelectMany(m => m.Settings.Select(d =>
        {
            var file = FileValue(d);
            var change = applied.GetValueOrDefault(d.Key);
            return new SettingDto(d.Key, m.Code, d.Kind, Blank(change?.NewValue ?? file), file, change?.NewValue is not null, d.Min, d.Max, d.Choices, d.Required, change?.Maker,
                change?.VerifiedAt, waiting.TryGetValue(d.Key, out var w) ? Dto(w) : null);
        })).ToList();
        return new SettingsDto(settings, approvals.IsRequired(SettingChange.RecordType) || currentUser.IsSupervisedIn("core"), await ListAsync(SettingKind.Account, cancellationToken),
            await ListAsync(SettingKind.Currency, cancellationToken), await ListAsync(SettingKind.Warehouse, cancellationToken));
    }

    public async Task<IReadOnlyList<SettingChangeDto>> HistoryAsync(string? key, CancellationToken cancellationToken) =>
        [.. (await store.HistoryAsync(string.IsNullOrWhiteSpace(key) ? null : key.Trim(), HistoryRows, cancellationToken)).Select(Dto)];

    /// <summary>All or none. Entering what applies already takes back a change that waits.</summary>
    public async Task<Result<SettingsDto>> ChangeAsync(ChangeSettingsRequest request, CancellationToken cancellationToken)
    {
        var changes = request.Changes ?? [];
        if (changes.Count == 0 || changes.Select(c => c.Key).Distinct(StringComparer.OrdinalIgnoreCase).Count() != changes.Count)
        {
            return SettingErrors.Nothing;
        }

        var applied = (await store.AppliedAsync(cancellationToken)).ToDictionary(c => c.Key);
        var waiting = (await store.WaitingAsync(cancellationToken)).ToDictionary(c => c.Key);
        foreach (var (key, value) in changes)
        {
            if (Find(key) is not { } setting)
            {
                return SettingErrors.Unknown(key);
            }

            var file = FileValue(setting);
            var valid = value is null ? Result<string>.Success(file ?? string.Empty) : await CheckAsync(setting, value, cancellationToken);
            if (valid.IsFailure)
            {
                return valid.Error;
            }

            var now = applied.GetValueOrDefault(setting.Key)?.NewValue ?? file ?? string.Empty;
            var pending = waiting.GetValueOrDefault(setting.Key);
            if (valid.Value == now)
            {
                if (pending is not null)
                {
                    store.Remove(pending);
                }

                continue;
            }

            var target = valid.Value == (file ?? string.Empty) ? null : valid.Value;
            if (pending is null)
            {
                store.Add(pending = new SettingChange(setting.Key, Blank(now), target));
            }
            else
            {
                pending.Revise(Blank(now), target);
            }

            pending.ApplyApprovalPolicy(approvals, SettingChange.RecordType, currentUser, clock.UtcNow);
        }

        return await SaveAsync(cancellationToken) ? await GetAsync(cancellationToken) : SettingErrors.Busy;
    }

    public async Task<Result<SettingChangeDto>> DecideAsync(Guid id, bool approve, string? remarks, CancellationToken cancellationToken)
    {
        if (await store.GetAsync(id, cancellationToken) is not { } change)
        {
            return SettingErrors.NotFound(id);
        }

        // Weeks may have passed: the account may be closed or the module switched off by now.
        if (approve && change.NewValue is { } value)
        {
            var valid = Find(change.Key) is { } setting ? await CheckAsync(setting, value, cancellationToken) : SettingErrors.Unknown(change.Key);
            if (valid.IsFailure)
            {
                return valid.Error;
            }
        }

        var done = approve ? change.Approve(currentUser, remarks, clock.UtcNow) : change.Reject(currentUser, remarks, clock.UtcNow);
        if (done.IsFailure)
        {
            return done.Error;
        }

        return await SaveAsync(cancellationToken) ? Dto(change) : SettingErrors.Busy;
    }

    private async Task<bool> SaveAsync(CancellationToken cancellationToken)
    {
        if (!await unitOfWork.TrySaveChangesAsync(cancellationToken))
        {
            return false;
        }

        await loader.LoadAsync(CancellationToken.None); // saved already: apply it even when the caller has gone
        return true;
    }

    private SettingDefinition? Find(string key) =>
        registry.Enabled.SelectMany(m => m.Settings).FirstOrDefault(d => string.Equals(d.Key, key?.Trim(), StringComparison.OrdinalIgnoreCase));

    /// <summary>From the files and the environment, in the form <see cref="CheckAsync"/> gives; the standard when no file has it.</summary>
    private string? FileValue(SettingDefinition setting)
    {
        var value = new[] { setting.Key }.Concat(setting.Fallbacks).Select(k => Blank(overrides.FileValue(configuration, k))).FirstOrDefault(v => v is not null) ?? setting.Default;
        return setting.Kind switch
        {
            SettingKind.Flag => value?.ToLowerInvariant(),
            SettingKind.Choice => setting.Choices.FirstOrDefault(c => string.Equals(c, value, StringComparison.OrdinalIgnoreCase)) ?? value,
            _ => value,
        };
    }

    private async Task<Result<string>> CheckAsync(SettingDefinition setting, string given, CancellationToken cancellationToken)
    {
        var value = given.Trim();
        if (value.Length == 0)
        {
            return setting.Required ? SettingErrors.Invalid(setting.Key, "give a value.") : value;
        }

        switch (setting.Kind)
        {
            case SettingKind.Flag:
                return value.ToLowerInvariant() is "true" or "false" ? value.ToLowerInvariant() : SettingErrors.Invalid(setting.Key, "give true or false.");
            case SettingKind.Number:
                return int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var number) && number >= setting.Min && number <= setting.Max
                    ? number.ToString(CultureInfo.InvariantCulture)
                    : SettingErrors.Invalid(setting.Key, $"give a whole number from {setting.Min} to {setting.Max}.");
            case SettingKind.Text:
                return value.Length <= setting.Max && !value.Any(char.IsControl) ? value : SettingErrors.Invalid(setting.Key, $"at most {setting.Max} characters on one line.");
            case SettingKind.Choice:
                return setting.Choices.FirstOrDefault(c => string.Equals(c, value, StringComparison.OrdinalIgnoreCase)) is { } choice
                    ? choice
                    : SettingErrors.Invalid(setting.Key, $"give one of {string.Join(", ", setting.Choices)}.");
            default:
                var found = (await ListAsync(setting.Kind, cancellationToken)).FirstOrDefault(c => string.Equals(c.Code, value, StringComparison.OrdinalIgnoreCase));
                return found is null ? SettingErrors.Invalid(setting.Key, $"{value} was not found, or is not in use.")
                    : setting.Kind == SettingKind.Account && !setting.Choices.Contains(found.Type)
                        ? SettingErrors.Invalid(setting.Key, $"{found.Code} {found.Name} is of type {found.Type}; it must be {string.Join(" or ", setting.Choices)}.")
                        : found.Code;
        }
    }

    private async Task<IReadOnlyList<SettingChoice>> ListAsync(SettingKind kind, CancellationToken cancellationToken)
    {
        if (!_lists.TryGetValue(kind, out var list))
        {
            _lists[kind] = list = choices.FirstOrDefault(c => c.Kind == kind) is { } source ? await source.ListAsync(cancellationToken) : [];
        }

        return list;
    }

    private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static SettingChangeDto Dto(SettingChange c) =>
        new(c.Id, c.Key, c.OldValue, c.NewValue, c.Status, c.Maker, c.ModifiedAt is { } at && c.Status == ApprovalStatus.Pending ? at : c.CreatedAt, c.VerifiedBy, c.VerifiedAt, c.VerifierRemarks);
}
