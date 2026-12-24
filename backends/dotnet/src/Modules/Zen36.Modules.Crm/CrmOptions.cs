namespace Zen36.Modules.Crm;

public sealed class CrmOptions
{
    public const string SectionName = "Crm";

    /// <summary>What a new opportunity starts with; the form may change it.</summary>
    public string CurrencyCode { get; set; } = "KES";

    /// <summary>Resolve-by time for a new ticket, in hours, per priority.</summary>
    public int LowResolveHours { get; set; } = 72;

    public int NormalResolveHours { get; set; } = 24;

    public int HighResolveHours { get; set; } = 8;

    public int UrgentResolveHours { get; set; } = 4;
}
