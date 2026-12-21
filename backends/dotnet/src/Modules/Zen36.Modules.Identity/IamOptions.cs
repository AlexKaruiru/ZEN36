namespace Zen36.Modules.Identity;

/// <summary>"Iam" section: sign-in and password rules.</summary>
public sealed class IamOptions
{
    public const string SectionName = "Iam";

    public int AccessTokenMinutes { get; set; } = 15;

    public int RefreshTokenDays { get; set; } = 7;

    /// <summary>Wrong passwords in a row before the account locks (an administrator unlocks it).</summary>
    public int MaxFailedLogins { get; set; } = 3;

    /// <summary>Minimum password length (never below 8).</summary>
    public int PasswordMinLength { get; set; } = 10;

    public bool PasswordRequireLetter { get; set; } = true;

    public bool PasswordRequireDigit { get; set; } = true;

    public bool PasswordRequireUppercase { get; set; }

    public bool PasswordRequireLowercase { get; set; }

    public bool PasswordRequireSymbol { get; set; }

    /// <summary>Minutes without any refresh before the session ends (sign in again); 0 = no idle limit.</summary>
    public int IdleTimeoutMinutes { get; set; } = 30;

    /// <summary>Hours a session (one sign-in and its refreshes) may last however active it is; 0 = no limit.</summary>
    public int SessionMaxHours { get; set; } = 12;

    /// <summary>How many previous passwords cannot be reused.</summary>
    public int PasswordHistory { get; set; } = 3;

    /// <summary>Days before a password must be changed; 0 = never (or per user: PasswordNeverExpires).</summary>
    public int PasswordExpiryDays { get; set; } = 90;

    /// <summary>PBKDF2-SHA256 cost. Raising it upgrades each hash at that user's next sign-in.</summary>
    public int PasswordHashIterations { get; set; } = 600_000;

    /// <summary>
    /// Client has branches (e.g. a school with a main campus and branch campuses). Off = one site: no branch units and no
    /// per-user branch scope (everyone sees everything; any scope rows already saved are ignored). Departments work either way.
    /// </summary>
    public bool Branches { get; set; }

    /// <summary>One-time secret for POST iam/bootstrap (first administrator). Only works while no user exists. Keep it out of git.</summary>
    public string BootstrapToken { get; set; } = string.Empty;
}
