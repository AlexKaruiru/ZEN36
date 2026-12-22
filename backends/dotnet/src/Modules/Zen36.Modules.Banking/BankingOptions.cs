namespace Zen36.Modules.Banking;

/// <summary>Section "Banking" of appsettings.</summary>
public sealed class BankingOptions
{
    public const string SectionName = "Banking";

    /// <summary>Shown in messages, e.g. the core banking product name.</summary>
    public string SystemName { get; set; } = "Core banking";

    /// <summary>Core branch for staff whose department does not resolve to a mapped branch; empty = such staff are reported, not provisioned.</summary>
    public string DefaultCoreBranch { get; set; } = string.Empty;

    public GatewayOptions Gateway { get; set; } = new();
}

public sealed class GatewayOptions
{
    /// <summary>Off (nothing sent) or Simulate (every change succeeds, ids SIM-&lt;staff&gt;). A real adapter per core banking product replaces it.</summary>
    public string Mode { get; set; } = "Off";

    /// <summary>A failed request is retried by "process" until it has this many attempts.</summary>
    public int MaxAttempts { get; set; } = 5;
}
