namespace Zen36.SharedKernel.Notifications;

/// <summary>One record that waits for a decision.</summary>
/// <param name="RecordType">As in the approval settings, e.g. "fin.ar_invoice"; the frontend has the words.</param>
/// <param name="About">Who or what it is about.</param>
/// <param name="CurrencyCode">Null: the base currency.</param>
/// <param name="Since">When it was entered or last corrected.</param>
public sealed record WaitingApproval(
    string RecordType, string Number, string? About, decimal? Amount, string? CurrencyCode, string Path, string? Maker, DateTimeOffset Since);

/// <summary>For what a module lets people approve without <see cref="Auditing.ApprovableEntity"/>; everything else is found by <see cref="ApprovalNotice"/>.</summary>
public interface IWaitingSource
{
    /// <param name="mine">True: what the current user entered and others decide on. False: what the current user may decide on now.</param>
    Task<IReadOnlyList<WaitingApproval>> WaitingAsync(bool mine, CancellationToken cancellationToken);
}

public static class PartyKinds
{
    public const string Customer = "customer";
    public const string Supplier = "supplier";
}

/// <summary>The names of customers and suppliers by their code.</summary>
public interface IPartyNames
{
    Task<IReadOnlyDictionary<string, string>> OfAsync(string kind, CancellationToken cancellationToken);
}
