using Zen36.SharedKernel.Auditing;

namespace Zen36.SharedKernel.Notifications;

/// <summary>
/// How one kind of record with approval is told about: who may decide on it, what to call it and where its screen is. A module
/// lists its own; the core tells the checkers when one waits and the maker when it is decided. The services do nothing for it.
/// </summary>
public sealed class ApprovalNotice
{
    private readonly Func<ApprovableEntity, string> _recordType;
    private readonly Func<ApprovableEntity, string> _number;
    private readonly Func<ApprovableEntity, string> _key;

    private ApprovalNotice(Type entity, string permission, string path, Func<ApprovableEntity, string> recordType, Func<ApprovableEntity, string> number, Func<ApprovableEntity, string> key)
    {
        (Entity, Permission, Path) = (entity, permission, path);
        (_recordType, _number, _key) = (recordType, number, key);
    }

    public Type Entity { get; }

    /// <summary>Of whoever may approve it.</summary>
    public string Permission { get; }

    /// <summary>The address of its screen as in the frontend's list of screens, e.g. "/ledger/budgets/:code".</summary>
    public string Path { get; }

    /// <param name="permission">Of whoever may approve it.</param>
    /// <param name="path">The screen of one record; its last ":part" is replaced by <paramref name="key"/> (the id when left out).</param>
    /// <param name="recordType">As in the approval settings, e.g. "fin.ar_invoice".</param>
    /// <param name="number">What people call the record.</param>
    /// <param name="key">What the address has, when that is not the id.</param>
    public static ApprovalNotice For<T>(string permission, string path, string recordType, Func<T, string> number, Func<T, string>? key = null)
        where T : ApprovableEntity => For(permission, path, _ => recordType, number, key);

    /// <inheritdoc cref="For{T}(string, string, string, Func{T, string}, Func{T, string}?)"/>
    public static ApprovalNotice For<T>(string permission, string path, Func<T, string> recordType, Func<T, string> number, Func<T, string>? key = null)
        where T : ApprovableEntity =>
        new(typeof(T), permission, path, e => recordType((T)e), e => number((T)e), e => key is null ? e.Id.ToString() : key((T)e));

    public string RecordTypeOf(ApprovableEntity record) => _recordType(record);

    public string NumberOf(ApprovableEntity record) => _number(record);

    public string PathOf(ApprovableEntity record) =>
        Path.IndexOf("/:", StringComparison.Ordinal) is var at and >= 0 ? $"{Path[..at]}/{Uri.EscapeDataString(_key(record))}" : Path;
}
