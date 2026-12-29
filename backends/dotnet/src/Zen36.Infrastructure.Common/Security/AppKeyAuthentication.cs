using System.Globalization;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Zen36.Infrastructure.Common.Security;

/// <summary>An outside system that calls with a key of its own. The identity module knows the keys.</summary>
public interface IAppKeySource
{
    Task<AppKeyAnswer> CheckAsync(string key, string? address, CancellationToken cancellationToken);
}

/// <summary>Either who it is and what it may do, or why not (<paramref name="Status"/> 401, 403 or 429).</summary>
public sealed record AppKeyAnswer(string? UserName, IReadOnlyCollection<string> Permissions, int Status = 0, string? Code = null, string? Message = null, int RetryAfterSeconds = 0)
{
    public static AppKeyAnswer Refused(int status, string code, string message, int retryAfterSeconds = 0) => new(null, [], status, code, message, retryAfterSeconds);
}

/// <summary>Signs a call in by its X-Api-Key header. A bad key is never tried as something else.</summary>
internal sealed class AppKeyAuthenticationHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string Header = "X-Api-Key";

    private AppKeyAnswer? _refused;

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var address = Context.Connection.RemoteIpAddress is { } ip ? (ip.IsIPv4MappedToIPv6 ? ip.MapToIPv4() : ip).ToString() : null;
        var answer = await Context.RequestServices.GetRequiredService<IAppKeySource>().CheckAsync(Request.Headers[Header].ToString().Trim(), address, Context.RequestAborted);
        if (answer.UserName is not { } name)
        {
            _refused = answer;
            return AuthenticateResult.Fail(answer.Code ?? "refused");
        }

        Claim[] claims = [new("name", name), new("sub", name), .. answer.Permissions.Select(p => new Claim(HttpCurrentUser.PermissionClaim, p))];
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(new ClaimsIdentity(claims, Scheme.Name, "name", "role")), Scheme.Name));
    }

    protected override async Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        if (_refused is not { } r)
        {
            await base.HandleChallengeAsync(properties);
            return;
        }

        if (r.RetryAfterSeconds > 0)
        {
            Response.Headers.RetryAfter = r.RetryAfterSeconds.ToString(CultureInfo.InvariantCulture);
        }

        var problem = new ProblemDetails { Status = r.Status, Title = "Connected app refused", Detail = r.Message, Instance = Request.Path };
        problem.Extensions["code"] = r.Code;
        problem.Extensions["traceId"] = Context.TraceIdentifier;
        Response.StatusCode = r.Status;
        await Response.WriteAsJsonAsync(problem, options: null, contentType: "application/problem+json", Context.RequestAborted);
    }
}
