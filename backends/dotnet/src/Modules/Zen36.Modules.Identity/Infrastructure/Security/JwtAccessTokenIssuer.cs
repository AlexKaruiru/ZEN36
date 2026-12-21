using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Identity.Application.Interfaces;
using Zen36.Modules.Identity.Domain;

namespace Zen36.Modules.Identity.Infrastructure.Security;

/// <summary>RS256 access token: sub, name, email, jti, permission[] (and pwd_change while a password change is due).</summary>
internal sealed class JwtAccessTokenIssuer(IServiceProvider services, IOptions<AuthOptions> auth, IOptionsMonitor<IamOptions> options) : IAccessTokenIssuer
{
    private readonly JsonWebTokenHandler handler = new();

    public (string Token, DateTimeOffset ExpiresAt) Issue(AppUser user, IReadOnlyCollection<string> permissions, IReadOnlyCollection<string>? orgUnits, bool mustChangePassword, DateTimeOffset now)
    {
        var key = services.GetRequiredService<TokenSigningKey>(); // Internal mode only (External: login is refused before this)
        var expires = now.AddMinutes(Math.Clamp(options.CurrentValue.AccessTokenMinutes, 1, 60));
        var claims = new Dictionary<string, object>
        {
            ["sub"] = user.Id.ToString(),
            ["name"] = user.UserName,
            ["email"] = user.Email,
            ["jti"] = Guid.NewGuid().ToString("N"),
            [HttpCurrentUser.PermissionClaim] = permissions.ToArray(),
        };
        if (orgUnits is not null)
        {
            claims[HttpCurrentUser.OrgUnitClaim] = orgUnits.ToArray();
        }

        if (mustChangePassword)
        {
            claims["pwd_change"] = true;
        }

        var token = handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = auth.Value.Issuer,
            Audience = auth.Value.Audience,
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expires.UtcDateTime,
            Claims = claims,
            SigningCredentials = key.Credentials,
        });
        return (token, expires);
    }
}
