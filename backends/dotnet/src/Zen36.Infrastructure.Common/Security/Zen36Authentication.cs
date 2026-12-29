using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Zen36.Infrastructure.Common.Modularity;
using Zen36.SharedKernel;

namespace Zen36.Infrastructure.Common.Security;

/// <summary>
/// One sign-in story for every module: a bearer token is required on every endpoint (fallback policy) unless it is
/// [AllowAnonymous]. Internal mode checks ZEN36's own RS256 tokens; External mode an OIDC provider's, with permissions
/// added from the identity module (<see cref="IUserPermissionSource"/>). In Development a request without a token acts as
/// Auth:DevUserName (or X-Dev-User) holding every permission of the switched-on modules.
/// </summary>
public static class Zen36Authentication
{
    public const string Scheme = "Zen36";

    public const string DevScheme = "Zen36Dev";

    /// <summary>An outside system with a key of its own (X-Api-Key).</summary>
    public const string AppKeyScheme = "Zen36App";

    public static void AddZen36Authentication(this WebApplicationBuilder builder)
    {
        var section = builder.Configuration.GetSection(AuthOptions.SectionName);
        builder.Services.Configure<AuthOptions>(section);
        var auth = section.Get<AuthOptions>() ?? new();
        var allowDev = builder.Environment.IsDevelopment() && !string.IsNullOrWhiteSpace(auth.DevUserName);

        builder.Services.AddScoped<ICurrentUser, HttpCurrentUser>();
        var authentication = builder.Services.AddAuthentication(Scheme)
            .AddPolicyScheme(Scheme, "ZEN36", o => o.ForwardDefaultSelector = context =>
                context.Request.Headers.ContainsKey(AppKeyAuthenticationHandler.Header) ? AppKeyScheme
                : allowDev && string.IsNullOrEmpty(context.Request.Headers.Authorization) ? DevScheme : JwtBearerDefaults.AuthenticationScheme)
            .AddScheme<AuthenticationSchemeOptions, AppKeyAuthenticationHandler>(AppKeyScheme, null)
            .AddJwtBearer(o =>
            {
                o.MapInboundClaims = false;
                o.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidAudience = auth.Audience,
                    NameClaimType = auth.IsExternal ? "preferred_username" : "name",
                    ClockSkew = TimeSpan.FromSeconds(30),
                };
                if (auth.IsExternal)
                {
                    o.Authority = auth.Authority;
                }
                else
                {
                    o.TokenValidationParameters.ValidIssuer = auth.Issuer;
                }
            });

        if (auth.IsExternal)
        {
            builder.Services.AddTransient<IClaimsTransformation, ExternalPermissionsTransformation>();
        }
        else
        {
            builder.Services.AddSingleton<TokenSigningKey>();
            builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
                .Configure<TokenSigningKey>((o, key) => o.TokenValidationParameters.IssuerSigningKey = key.Key);
        }

        if (allowDev)
        {
            authentication.AddScheme<AuthenticationSchemeOptions, DevAuthenticationHandler>(DevScheme, null);
        }

        builder.Services.AddAuthorization(o => o.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
    }

    /// <summary>Internal mode: GET /.well-known/jwks.json, the public signing key for other services and gateways.</summary>
    public static IEndpointConventionBuilder? MapZen36Jwks(this IEndpointRouteBuilder app)
    {
        var auth = app.ServiceProvider.GetRequiredService<IOptions<AuthOptions>>().Value;
        return auth.IsExternal
            ? null
            : app.MapGet("/.well-known/jwks.json", (TokenSigningKey key) => Results.Json(new { keys = new[] { key.PublicJwk } })).AllowAnonymous();
    }
}

/// <summary>External mode: what the identity module grants a user signed in elsewhere. Null: unknown or not allowed in.</summary>
public interface IUserPermissionSource
{
    Task<IReadOnlyCollection<string>?> GetPermissionsAsync(string userName, CancellationToken cancellationToken);

    /// <summary>Units the user may see; null = every unit.</summary>
    Task<IReadOnlyCollection<string>?> GetOrgUnitsAsync(string userName, CancellationToken cancellationToken);
}

internal sealed class ExternalPermissionsTransformation(IServiceProvider services) : IClaimsTransformation
{
    private const string Marker = "zen36_permissions_loaded";

    public async Task<ClaimsPrincipal> TransformAsync(ClaimsPrincipal principal)
    {
        if (principal.Identity is not { IsAuthenticated: true, Name: { } name } || principal.HasClaim(c => c.Type == Marker))
        {
            return principal;
        }

        var source = services.GetService<IUserPermissionSource>();
        var granted = source is null ? null : await source.GetPermissionsAsync(name, CancellationToken.None);
        var identity = new ClaimsIdentity([new Claim(Marker, "1"), .. (granted ?? []).Select(p => new Claim(HttpCurrentUser.PermissionClaim, p))]);
        principal.AddIdentity(identity);
        return principal;
    }
}

internal sealed class DevAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder, IOptions<AuthOptions> auth, ModuleRegistry registry)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var header = Request.Headers[HttpCurrentUser.DevUserHeader].ToString().Trim();
        var name = string.IsNullOrEmpty(header) ? auth.Value.DevUserName : header[..Math.Min(header.Length, 100)];
        Claim[] claims = [new("name", name), new("sub", name), .. registry.Permissions.Select(p => new Claim(HttpCurrentUser.PermissionClaim, p))];
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, Scheme.Name, "name", "role"));
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme.Name)));
    }
}
