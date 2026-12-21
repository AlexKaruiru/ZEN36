using Zen36.Modules.Education.Application;

namespace Zen36.Modules.Education;

/// <summary>"Education" section.</summary>
public sealed class EducationOptions
{
    public const string SectionName = "Education";

    /// <summary>Currency of fee invoices (the students' AR accounts).</summary>
    public string CurrencyCode { get; set; } = string.Empty;

    /// <summary>Asset account that holds fees owed (e.g. 1110 Fees receivable).</summary>
    public string ReceivableAccountCode { get; set; } = string.Empty;

    /// <summary>Student AR account code = prefix + admission number (e.g. S2027001).</summary>
    public string CustomerPrefix { get; set; } = "S";

    /// <summary>What positions are based on: Mean (default), Total or Points.</summary>
    public RankBy RankBy { get; set; } = RankBy.Mean;
}
