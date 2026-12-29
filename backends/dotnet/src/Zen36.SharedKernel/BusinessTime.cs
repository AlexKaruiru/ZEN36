namespace Zen36.SharedKernel;

/// <summary>
/// The company's own day. Moments are stored in UTC, but "today", a document's date and the start of a day follow the
/// company's time zone (setting Company:TimeZone): at 01:00 in Nairobi it is still yesterday in UTC.
/// </summary>
public static class BusinessTime
{
    public const string DefaultZone = "Africa/Nairobi";

    /// <summary>One zone per installation, set once when the application starts.</summary>
    public static TimeZoneInfo Zone { get; private set; } = Find(DefaultZone);

    /// <summary>An unknown zone stops the start: a wrong day would reach invoices and tax returns unnoticed.</summary>
    public static void Use(string? zone) =>
        Zone = Find(string.IsNullOrWhiteSpace(zone) ? DefaultZone : zone.Trim());

    public static DateOnly DayOf(DateTimeOffset at) => DateOnly.FromDateTime(Local(at).DateTime);

    public static DateTimeOffset Local(DateTimeOffset at) => TimeZoneInfo.ConvertTime(at, Zone);

    /// <summary>The moment (UTC) this day begins for the company.</summary>
    public static DateTimeOffset StartOf(DateOnly day)
    {
        var local = day.ToDateTime(TimeOnly.MinValue);
        while (Zone.IsInvalidTime(local)) // the clock is put forward at midnight in a few countries
        {
            local = local.AddMinutes(30);
        }
        return new DateTimeOffset(local, Zone.GetUtcOffset(local)).ToUniversalTime();
    }

    /// <summary>
    /// Windows knows zones by other names, and translates them itself only with globalization data, which this product
    /// leaves out (InvariantGlobalization). Another country: add its zone here, or give the Windows name in the setting.
    /// </summary>
    private static TimeZoneInfo Find(string id) =>
        TimeZoneInfo.TryFindSystemTimeZoneById(id, out var zone) ? zone
            : TimeZoneInfo.FindSystemTimeZoneById(OnWindows.GetValueOrDefault(id, id));

    private static Dictionary<string, string> OnWindows => new(StringComparer.OrdinalIgnoreCase)
    {
        ["Africa/Nairobi"] = "E. Africa Standard Time",
        ["Africa/Kampala"] = "E. Africa Standard Time",
        ["Africa/Dar_es_Salaam"] = "E. Africa Standard Time",
        ["Africa/Addis_Ababa"] = "E. Africa Standard Time",
        ["Africa/Mogadishu"] = "E. Africa Standard Time",
        ["Africa/Kigali"] = "South Africa Standard Time",
        ["Africa/Lusaka"] = "South Africa Standard Time",
        ["Africa/Harare"] = "South Africa Standard Time",
        ["Africa/Johannesburg"] = "South Africa Standard Time",
        ["Africa/Juba"] = "South Sudan Standard Time",
        ["Africa/Lagos"] = "W. Central Africa Standard Time",
        ["Africa/Kinshasa"] = "W. Central Africa Standard Time",
        ["Africa/Accra"] = "Greenwich Standard Time",
        ["Africa/Cairo"] = "Egypt Standard Time",
    };
}
