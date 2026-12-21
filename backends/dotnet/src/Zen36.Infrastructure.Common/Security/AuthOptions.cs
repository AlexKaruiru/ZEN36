namespace Zen36.Infrastructure.Common.Security;

/// <summary>"Auth" section. Internal: ZEN36 signs its own tokens (core identity module). External: an OIDC provider does.</summary>
public sealed class AuthOptions
{
    public const string SectionName = "Auth";

    /// <summary>"Internal" (default) or "External".</summary>
    public string Mode { get; set; } = "Internal";

    public string Issuer { get; set; } = "zen36";

    public string Audience { get; set; } = "zen36-api";

    /// <summary>External mode: the OIDC authority (its JWKS is fetched from there).</summary>
    public string Authority { get; set; } = string.Empty;

    /// <summary>Internal mode: PEM file with the RSA private key that signs tokens. Required outside Development.</summary>
    public string SigningKeyPath { get; set; } = string.Empty;

    /// <summary>Development only: requests without a token act as this user (or the X-Dev-User header), with every permission.</summary>
    public string DevUserName { get; set; } = string.Empty;

    public bool IsExternal => string.Equals(Mode, "External", StringComparison.OrdinalIgnoreCase);
}
