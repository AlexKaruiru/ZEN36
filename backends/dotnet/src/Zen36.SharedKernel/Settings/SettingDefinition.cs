namespace Zen36.SharedKernel.Settings;

public enum SettingKind
{
    Flag,
    Number,
    Text,
    Choice,

    /// <summary>A ledger account code; <see cref="SettingDefinition.Choices"/> are the account types that fit.</summary>
    Account,
    Currency,
    Warehouse,
}

/// <summary>
/// One setting that a client may change on the settings screen. Everything else in appsettings (secrets, paths, gateways,
/// rounding, code prefixes that existing records rely on) stays in the file: what is not declared cannot be changed.
/// </summary>
/// <param name="Key">The configuration key, e.g. "Crm:LowResolveHours".</param>
/// <param name="Default">What applies when no file sets it either.</param>
public sealed record SettingDefinition(string Key, SettingKind Kind, string? Default)
{
    public int? Min { get; init; }

    public int? Max { get; init; }

    public IReadOnlyList<string> Choices { get; init; } = [];

    /// <summary>False: it may be left empty.</summary>
    public bool Required { get; init; } = true;

    /// <summary>Keys that give the value when <see cref="Key"/> itself is not set, nearest first.</summary>
    public IReadOnlyList<string> Fallbacks { get; init; } = [];
}

/// <summary>Short ways to declare settings in a module.</summary>
public static class Setting
{
    public static SettingDefinition Flag(string key, bool standard) => new(key, SettingKind.Flag, standard ? "true" : "false");

    public static SettingDefinition Number(string key, int standard, int min, int max) =>
        new(key, SettingKind.Number, standard.ToString(System.Globalization.CultureInfo.InvariantCulture)) { Min = min, Max = max };

    /// <summary>May be left empty. <paramref name="max"/>: most characters.</summary>
    public static SettingDefinition Text(string key, string? standard, int max) => new(key, SettingKind.Text, standard) { Max = max, Required = false };

    public static SettingDefinition Choice<TEnum>(string key, TEnum standard)
        where TEnum : struct, Enum => new(key, SettingKind.Choice, standard.ToString()) { Choices = Enum.GetNames<TEnum>() };

    public static SettingDefinition OneOf(string key, string standard, IReadOnlyList<string> values) => new(key, SettingKind.Choice, standard) { Choices = values };

    /// <param name="types">Account types that fit: Asset, Liability, Equity, Income, Expense.</param>
    public static SettingDefinition Account(string key, params string[] types) => new(key, SettingKind.Account, null) { Choices = types };

    public static SettingDefinition Currency(string key, string standard) => new(key, SettingKind.Currency, standard);

    public static SettingDefinition Warehouse(string key) => new(key, SettingKind.Warehouse, null);

    /// <summary>Does this record (e.g. "fin.ar_invoice") need a second person? Read by the approval policy.</summary>
    public static SettingDefinition Approval(string recordType)
    {
        var dot = recordType.IndexOf('.');
        var module = $"Approvals:Modules:{recordType[..dot]}";
        return new($"{module}:Records:{recordType[(dot + 1)..]}", SettingKind.Flag, "true") { Fallbacks = [$"{module}:Required", "Approvals:RequiredByDefault"] };
    }
}

/// <summary>What a setting of <see cref="Kind"/> can be set to. The module that owns the records provides it.</summary>
public interface ISettingChoices
{
    SettingKind Kind { get; }

    /// <summary>Those in use only.</summary>
    Task<IReadOnlyList<SettingChoice>> ListAsync(CancellationToken cancellationToken);
}

/// <param name="Type">Account type; null for the others.</param>
public sealed record SettingChoice(string Code, string Name, string? Type = null);
