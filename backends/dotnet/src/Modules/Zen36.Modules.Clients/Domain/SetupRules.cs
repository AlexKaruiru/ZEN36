using System.Net.Mail;
using System.Reflection;
using System.Text.RegularExpressions;
using Zen36.SharedKernel;

namespace Zen36.Modules.Clients.Domain;

/// <summary>A module we sell and those it cannot do without.</summary>
public sealed record SoldModule(string Code, string Name, IReadOnlyList<string> Needs);

public static partial class SetupRules
{
    private const int LongText = 2000;

    /// <summary>Tidied (trimmed, empty is null, codes as we write them), or what cannot be right even in a half-filled form.</summary>
    public static Result<ClientSetup> Check(ClientSetup setup, IReadOnlyList<SoldModule> sold)
    {
        foreach (var text in typeof(ClientSetup).GetProperties().Where(p => p.PropertyType == typeof(string)))
        {
            var limit = text.Name is nameof(ClientSetup.DataToMove) or nameof(ClientSetup.Remarks) or nameof(ClientSetup.OtherSystems) ? LongText : 200;
            if ((text.GetValue(setup) as string)?.Length > limit)
            {
                return ClientErrors.Invalid($"{text.Name} has at most {limit} characters.");
            }
        }

        var s = Tidy(setup);
        if (s.Modules.Concat(s.NoApprovalIn).FirstOrDefault(m => sold.All(x => x.Code != m)) is { } unknown)
        {
            return ClientErrors.Invalid($"There is no module '{unknown}'.");
        }

        return true switch
        {
            _ when s.Country is not null && !Country().IsMatch(s.Country) => ClientErrors.Invalid("The country has two letters, such as KE."),
            _ when s.Currency is not null && !Currency().IsMatch(s.Currency) => ClientErrors.Invalid("The currency has three letters, such as KES."),
            _ when s.TimeZone is not null && !BusinessTime.Zones.Contains(s.TimeZone) => ClientErrors.Invalid($"'{s.TimeZone}' is not one of the time zones offered."),
            _ when s.YearStartMonth is < 1 or > 12 => ClientErrors.Invalid("The month a year starts in is 1 to 12."),
            _ when s.PasswordMinLength is < 8 or > 64 => ClientErrors.Invalid("A password has at least 8 to 64 characters."),
            _ when s.PasswordExpiryDays is < 0 or > 730 => ClientErrors.Invalid("Passwords expire after 0 (never) to 730 days."),
            _ when s.IdleTimeoutMinutes is < 1 or > 480 => ClientErrors.Invalid("The time without activity is 1 to 480 minutes."),
            _ when s.ContactEmail is not null && !IsMail(s.ContactEmail) => ClientErrors.Invalid($"'{s.ContactEmail}' is not an email address."),
            _ when s.MailFrom is not null && !IsMail(s.MailFrom) => ClientErrors.Invalid($"'{s.MailFrom}' is not an email address."),
            _ when s.WebAddress is not null && !(Uri.TryCreate(s.WebAddress, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps) =>
                ClientErrors.Invalid("The web address starts with https://."),
            _ => s,
        };
    }

    /// <summary>What must be known before an installation can be made, as the names of the fields; "needs:proc:inv" when a module lacks another.</summary>
    public static IReadOnlyList<string> Missing(ClientSetup s, IReadOnlyList<SoldModule> sold)
    {
        (string Field, bool There)[] wanted =
        [
            ("legalName", s.LegalName is not null), ("country", s.Country is not null), ("contactName", s.ContactName is not null), ("contactPhone", (s.ContactPhone ?? s.ContactEmail) is not null),
            ("stack", s.Stack is not null), ("hosting", s.Hosting is not null), ("webAddress", s.WebAddress is not null), ("modules", s.Modules.Count > 0),
            ("currency", s.Currency is not null), ("timeZone", s.TimeZone is not null), ("yearStartMonth", s.YearStartMonth is not null), ("oldSystem", s.OldSystem is not null),
        ];
        return
        [
            .. wanted.Where(w => !w.There).Select(w => w.Field),
            .. sold.Where(m => s.Modules.Contains(m.Code)).SelectMany(m => m.Needs.Where(n => !s.Modules.Contains(n)).Select(n => $"needs:{m.Code}:{n}")),
        ];
    }

    private static ClientSetup Tidy(ClientSetup s)
    {
        var tidy = s with
        {
            Modules = [.. (s.Modules ?? []).Select(m => m.Trim().ToLowerInvariant()).Distinct()],
            NoApprovalIn = [.. (s.NoApprovalIn ?? []).Select(m => m.Trim().ToLowerInvariant()).Distinct()],
            Country = s.Country?.ToUpperInvariant(),
            Currency = s.Currency?.ToUpperInvariant(),
        };
        foreach (var text in typeof(ClientSetup).GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => p.PropertyType == typeof(string)))
        {
            var value = (text.GetValue(tidy) as string)?.Trim();
            text.SetValue(tidy, string.IsNullOrEmpty(value) ? null : value); // init-only: this copy is ours
        }

        return tidy;
    }

    private static bool IsMail(string value) => MailAddress.TryCreate(value, out var mail) && mail.Address == value;

    [GeneratedRegex("^[A-Z]{2}$")]
    private static partial Regex Country();

    [GeneratedRegex("^[A-Z]{3}$")]
    private static partial Regex Currency();
}
