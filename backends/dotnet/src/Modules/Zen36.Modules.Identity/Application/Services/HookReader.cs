using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Zen36.Modules.Identity.Domain;
using Zen36.SharedKernel;

namespace Zen36.Modules.Identity.Application.Services;

/// <summary>Finds our fields in what another system sent. The same rules as HookReader in Java.</summary>
public static partial class HookReader
{
    private sealed class NotReadable(string kind) : Exception(kind);

    public static (JsonArray Rows, List<ImportProblem> Problems) Read(JsonElement body, string? rowsAt, IReadOnlyList<ImportHookField> fields, ImportTargetInfo target)
    {
        var rows = new JsonArray();
        var problems = new List<ImportProblem>();
        var found = rowsAt is null ? body : At(body, rowsAt);
        List<JsonElement> records = found?.ValueKind switch
        {
            JsonValueKind.Array => [.. found.Value.EnumerateArray()],
            JsonValueKind.Object => [found.Value],
            _ => [],
        };
        if (records.Count is 0 or > RowImport.MaxRows)
        {
            problems.Add(new ImportProblem(1, "hook.rows", $"1 to {RowImport.MaxRows} records are needed{(rowsAt is null ? "" : $" at {rowsAt}")}, not {records.Count}."));
            return (rows, problems);
        }

        for (var i = 0; i < records.Count; i++)
        {
            var row = new JsonObject();
            foreach (var field in target.Fields)
            {
                var from = fields.FirstOrDefault(f => f.Field == field.Name);
                var text = string.Empty;
                try
                {
                    text = Text(from?.From is null ? null : At(records[i], from.From)) ?? from?.Value;
                    if (text is not null)
                    {
                        row[field.Name] = Convert(field, text);
                    }
                    else if (field.Required)
                    {
                        problems.Add(new ImportProblem(i + 1, "hook.missing", $"{field.Name}: nothing found{(from?.From is null ? "" : $" at {from.From}")}."));
                    }
                }
                catch (NotReadable e)
                {
                    var shown = string.IsNullOrEmpty(text) ? from!.From : text.Length > 50 ? text[..50] : text;
                    problems.Add(new ImportProblem(i + 1, "hook.value", $"{field.Name}: {shown} is not {e.Message}."));
                }
            }

            rows.Add(row);
        }

        return (rows, problems);
    }

    /// <summary>customer.name, lines.0.sku. Null when there is nothing.</summary>
    private static JsonElement? At(JsonElement from, string path)
    {
        var at = from;
        foreach (var step in path.Split('.'))
        {
            if (at.ValueKind == JsonValueKind.Object && at.TryGetProperty(step, out var inside))
            {
                at = inside;
            }
            else if (at.ValueKind == JsonValueKind.Array && int.TryParse(step, NumberStyles.None, CultureInfo.InvariantCulture, out var place) && place < at.GetArrayLength())
            {
                at = at[place];
            }
            else
            {
                return null;
            }
        }

        return at;
    }

    private static string? Text(JsonElement? value)
    {
        var text = value?.ValueKind switch
        {
            null or JsonValueKind.Null or JsonValueKind.Undefined => null,
            JsonValueKind.String => value.Value.GetString()!.Trim(),
            JsonValueKind.Object or JsonValueKind.Array => throw new NotReadable("one value"),
            _ => value.Value.GetRawText(),
        };
        return string.IsNullOrEmpty(text) ? null : text;
    }

    private static JsonNode Convert(ImportField field, string text)
    {
        switch (field.Type)
        {
            case "number":
                return Number(text) ?? throw new NotReadable("a number");
            case "whole":
                return Number(text) is { } n && n == decimal.Truncate(n) && n is >= int.MinValue and <= int.MaxValue ? (int)n : throw new NotReadable("a whole number");
            case "day":
                return text.Length >= 10 && (text.Length == 10 || text[10] is 'T' or ' ') && DateOnly.TryParseExact(text[..10], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _)
                    ? text[..10] : throw new NotReadable("a day such as 2027-01-31");
            case "choice":
                return field.Choices!.FirstOrDefault(c => c.Equals(text, StringComparison.OrdinalIgnoreCase)) ?? throw new NotReadable("one of " + string.Join(", ", field.Choices!));
            case "yesNo":
                return text.ToLowerInvariant() switch
                {
                    "true" or "yes" or "y" or "1" => true,
                    "false" or "no" or "n" or "0" => false,
                    _ => throw new NotReadable("yes or no"),
                };
            default:
                return text.Contains('\0') ? throw new NotReadable("text") : text;
        }
    }

    /// <summary>1200.5 or 1,200.50; never 1,5, which means something else elsewhere.</summary>
    private static decimal? Number(string text) =>
        NumberPattern().IsMatch(text) && decimal.TryParse(text, NumberStyles.Number | NumberStyles.AllowExponent, CultureInfo.InvariantCulture, out var n) ? n : null;

    [GeneratedRegex(@"^-?([0-9]+|[0-9]{1,3}(,[0-9]{3})+)(\.[0-9]+)?([eE][+-]?[0-9]{1,2})?$")]
    private static partial Regex NumberPattern();
}
