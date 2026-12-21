namespace Zen36.Modules.Identity;

/// <summary>"Iam" section: sign-in and password rules.</summary>
public sealed class IamOptions
{
    public const string SectionName = "Iam";

    public int AccessTokenMinutes { get; set; } = 15;

    public int RefreshTokenDays { get; set; } = 7;

    /// <summary>Wrong passwords in a row before the account locks (an administrator unlocks it).</summary>
    public int MaxFailedLogins { get; set; } = 3;

    public int PasswordMinLength { get; set; } = 10;

    /// <summary>How many previous passwords cannot be reused.</summary>
    public int PasswordHistory { get; set; } = 5;

    /// <summary>Days before a password must be changed; 0 = never.</summary>
    public int PasswordExpiryDays { get; set; } = 90;

    /// <summary>PBKDF2-SHA256 cost. Raising it upgrades each hash at that user's next sign-in.</summary>
    public int PasswordHashIterations { get; set; } = 600_000;

    /// <summary>One-time secret for POST iam/bootstrap (first administrator). Only works while no user exists. Keep it out of git.</summary>
    public string BootstrapToken { get; set; } = string.Empty;
}
