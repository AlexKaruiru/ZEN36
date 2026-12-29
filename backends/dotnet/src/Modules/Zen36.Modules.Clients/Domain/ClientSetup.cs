namespace Zen36.Modules.Clients.Domain;

public enum ClientStack
{
    DotNet,
    Java,
}

public enum ClientHosting
{
    /// <summary>On a server we run.</summary>
    Ours,

    /// <summary>On the client's own server.</summary>
    Theirs,
}

public enum ClientStage
{
    /// <summary>The form is being filled in; things may be missing.</summary>
    Preparing,

    /// <summary>Complete: the installation can be made.</summary>
    Ready,

    Live,

    /// <summary>No longer a client; kept for the record.</summary>
    Ended,
}

/// <summary>Where the data to start with comes from.</summary>
public enum OldSystem
{
    Nothing,
    Excel,
    AnotherErp,
    OwnDatabase,
    CoreBanking,
    Paper,
}

/// <summary>
/// What a client has, as filled in step by step: everything may be empty until the client is Ready. Never a password or key:
/// those are set on the client's server only.
/// </summary>
public sealed record ClientSetup
{
    // The company
    public string? LegalName { get; init; }

    public string? TaxPin { get; init; }

    public string? Industry { get; init; }

    /// <summary>Two letters, "KE".</summary>
    public string? Country { get; init; }

    public string? ContactName { get; init; }

    public string? ContactPhone { get; init; }

    public string? ContactEmail { get; init; }

    // The installation
    public ClientStack? Stack { get; init; }

    public ClientHosting? Hosting { get; init; }

    public string? WebAddress { get; init; }

    public DateOnly? GoLive { get; init; }

    // Modules, in the order of the menu
    public IReadOnlyList<string> Modules { get; init; } = [];

    // Money and time
    public string? Currency { get; init; }

    public string? TimeZone { get; init; }

    public int? YearStartMonth { get; init; }

    public bool Branches { get; init; }

    // Approvals and sign-in
    public bool ApprovalsRequired { get; init; } = true;

    /// <summary>Modules whose records need no second person.</summary>
    public IReadOnlyList<string> NoApprovalIn { get; init; } = [];

    public int? PasswordMinLength { get; init; }

    public int? PasswordExpiryDays { get; init; }

    public int? IdleTimeoutMinutes { get; init; }

    // Other systems
    public string? MailHost { get; init; }

    public string? MailFrom { get; init; }

    public bool Etims { get; init; }

    public bool MobileMoney { get; init; }

    public string? CoreBankingName { get; init; }

    public string? OtherSystems { get; init; }

    // Data to start with
    public OldSystem? OldSystem { get; init; }

    public string? OldSystemName { get; init; }

    public string? DataToMove { get; init; }

    public string? Remarks { get; init; }
}
