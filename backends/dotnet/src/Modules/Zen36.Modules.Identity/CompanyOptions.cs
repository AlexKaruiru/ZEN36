using Zen36.SharedKernel;

namespace Zen36.Modules.Identity;

/// <summary>"Company" section. <see cref="Application.Services.SettingsLoader"/> hands the zone to <see cref="BusinessTime"/>.</summary>
public sealed class CompanyOptions
{
    public const string SectionName = "Company";

    public string TimeZone { get; set; } = BusinessTime.DefaultZone;
}
