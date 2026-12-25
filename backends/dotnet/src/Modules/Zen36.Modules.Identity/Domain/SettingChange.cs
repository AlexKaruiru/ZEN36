using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Identity.Domain;

public static class SettingErrors
{
    public static readonly Error Nothing = Error.Validation("iam.settings_empty", "Give at least one change, and each setting once.");

    public static readonly Error Busy = Error.Conflict("iam.settings_busy", "Someone else changed the same setting just now. Look at it again.");

    public static Error Unknown(string key) => Error.Validation("iam.setting_unknown", $"{key} cannot be changed here.");

    public static Error Invalid(string key, string why) => Error.Validation("iam.setting_invalid", $"{key}: {why}");

    public static Error NotFound(Guid id) => Error.NotFound("iam.setting_change_not_found", $"Setting change {id} was not found.");
}

/// <summary>
/// One change of one setting, maker-checker ("core.setting"). The last approved change of a key is what applies, so the rows
/// are the history as well. A key has at most one change waiting.
/// </summary>
public sealed class SettingChange : ApprovableEntity
{
    public const string RecordType = "core.setting";
    public const int MaxKey = 150;
    public const int MaxValue = 200;

    private SettingChange()
    {
    }

    public SettingChange(string key, string? oldValue, string? newValue)
    {
        Key = key;
        (OldValue, NewValue) = (oldValue, newValue);
    }

    public string Key { get; private set; } = string.Empty;

    /// <summary>What applied when the change was entered.</summary>
    public string? OldValue { get; private set; }

    /// <summary>Null: back to what the settings file says.</summary>
    public string? NewValue { get; private set; }

    /// <summary>Another value while it waits; whoever enters it becomes the maker.</summary>
    public void Revise(string? oldValue, string? newValue)
    {
        (OldValue, NewValue) = (oldValue, newValue);
        MarkEdited();
    }
}
