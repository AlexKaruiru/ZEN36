using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Zen36.Modules.Clients.Domain;

/// <summary>The settings file of a client's installation, for the stack it has, and what is left to do by hand. Holds no secrets.</summary>
public sealed partial record SettingsFile(string Name, string Content, IReadOnlyList<string> ToDo)
{
    private static readonly JsonSerializerOptions Readable = new() { WriteIndented = true, NewLine = "\n", Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public static SettingsFile For(ClientSetup s)
    {
        var values = new Dictionary<string, JsonNode?>(StringComparer.Ordinal)
        {
            ["Company:TimeZone"] = s.TimeZone,
            ["Licensing:EnabledModules"] = List(s.Modules),
            ["Menu:Order"] = List(s.Modules),
            ["Iam:Branches"] = s.Branches,
            ["Iam:PasswordMinLength"] = s.PasswordMinLength,
            ["Iam:PasswordExpiryDays"] = s.PasswordExpiryDays,
            ["Iam:IdleTimeoutMinutes"] = s.IdleTimeoutMinutes,
            ["Approvals:RequiredByDefault"] = s.ApprovalsRequired,
            ["Mail:Host"] = s.Stack == ClientStack.Java ? null : s.MailHost, // Java writes mail to a folder only, so far
            ["Mail:From"] = s.MailFrom,
            ["Notifications:AppUrl"] = s.WebAddress,
            ["Tax:Pin"] = Has(s, "tax") ? s.TaxPin : null,
            ["Banking:SystemName"] = Has(s, "bnk") ? s.CoreBankingName : null,
            ["Education:CurrencyCode"] = Has(s, "edu") ? s.Currency : null,
            ["Healthcare:CurrencyCode"] = Has(s, "hms") ? s.Currency : null,
        };
        foreach (var module in s.Modules.Append("core"))
        {
            values[$"Approvals:Modules:{module}:Required"] = s.ApprovalsRequired && !s.NoApprovalIn.Contains(module);
        }

        var java = s.Stack == ClientStack.Java;
        var root = new JsonObject();
        foreach (var (key, value) in values.Where(v => v.Value is not null))
        {
            var path = (java ? "zen36:" + Kebab().Replace(key, "$1-$2").ToLowerInvariant() : key).Split(':');
            var node = root;
            foreach (var part in path[..^1])
            {
                node = (JsonObject)(node[part] ??= new JsonObject());
            }

            node[path[^1]] = value;
        }

        // YAML reads JSON as it is, so Java takes the same shape under its own names.
        return new(java ? "application-local.yml" : "appsettings.Production.local.json", root.ToJsonString(Readable) + "\n", Rest(s));
    }

    /// <summary>What no file can do, in the order it is done.</summary>
    private static List<string> Rest(ClientSetup s)
    {
        (string What, bool Wanted)[] steps =
        [
            ("database", true), ("signingKey", true), ("fileStore", Has(s, "edms") || Has(s, "desk")), ("mailPassword", s.MailHost is not null && s.Stack != ClientStack.Java), ("mailNotSent", s.Stack == ClientStack.Java), ("firstAdministrator", true), ("company", true),
            ("branches", s.Branches), ("currency", Has(s, "fin")), ("financialYear", Has(s, "fin")), ("etims", s.Etims), ("mobileMoney", s.MobileMoney), ("coreBanking", Has(s, "bnk")),
            ("otherSystems", s.OtherSystems is not null), ("moveData", s.OldSystem is not (null or OldSystem.Nothing)), ("backup", true), ("training", true),
        ];
        return [.. steps.Where(x => x.Wanted).Select(x => x.What)];
    }

    private static bool Has(ClientSetup s, string module) => s.Modules.Contains(module);

    private static JsonArray List(IEnumerable<string> values) => new([.. values.Select(v => (JsonNode?)JsonValue.Create(v))]);

    [GeneratedRegex("([a-z0-9])([A-Z])")]
    private static partial Regex Kebab();
}
