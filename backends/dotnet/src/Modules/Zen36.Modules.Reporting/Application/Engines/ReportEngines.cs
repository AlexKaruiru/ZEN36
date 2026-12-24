using System.Globalization;
using System.Net;
using System.Text;
using Zen36.SharedKernel.Reporting;

namespace Zen36.Modules.Reporting.Application.Engines;

/// <summary>Lays out a dataset as a file. Business modules never see engines (plan.md section 11).</summary>
public interface IReportEngine
{
    string Format { get; }

    string ContentType { get; }

    string Extension { get; }

    byte[] Render(ReportDefinition report, ReportDataset data, IReadOnlyDictionary<string, string?> parameters, DateTimeOffset generatedAt, string generatedBy);
}

internal static class Cell
{
    public static string Text(object? value) => value switch
    {
        null => string.Empty,
        DateOnly d => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        DateTimeOffset t => t.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
        decimal m => m.ToString(CultureInfo.InvariantCulture),
        IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString() ?? string.Empty,
    };

    /// <summary>For people: 7,500.00 and 01 Dec 2026.</summary>
    public static string Readable(object? value, ReportColumnType type) => value switch
    {
        decimal m => m.ToString(type == ReportColumnType.Money ? "#,##0.00##" : "#,##0.####", CultureInfo.InvariantCulture),
        DateOnly d => d.ToString("dd MMM yyyy", CultureInfo.InvariantCulture),
        _ => Text(value),
    };
}

/// <summary>RFC 4180 CSV, UTF-8 with BOM (Excel opens it right). Text starting with = + - @ gets a leading ' (formula injection).</summary>
internal sealed class CsvReportEngine : IReportEngine
{
    public string Format => "csv";

    public string ContentType => "text/csv; charset=utf-8";

    public string Extension => "csv";

    public byte[] Render(ReportDefinition report, ReportDataset data, IReadOnlyDictionary<string, string?> parameters, DateTimeOffset generatedAt, string generatedBy)
    {
        var sb = new StringBuilder();
        Line(sb, report.Columns.Select(c => (object?)c.Label));
        foreach (var row in data.Rows)
        {
            Line(sb, row);
        }

        if (data.Totals is { } totals)
        {
            Line(sb, totals);
        }

        return [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(sb.ToString())];
    }

    private static void Line(StringBuilder sb, IEnumerable<object?> values)
    {
        sb.AppendJoin(',', values.Select(Field));
        sb.Append("\r\n");
    }

    private static string Field(object? value)
    {
        var text = Cell.Text(value);
        if (value is string && text.Length > 0 && text[0] is '=' or '+' or '-' or '@' or '\t' or '\r')
        {
            text = "'" + text;
        }

        return text.IndexOfAny([',', '"', '\r', '\n']) >= 0 ? "\"" + text.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"" : text;
    }
}

/// <summary>Printable HTML (browser print to PDF until a PDF engine is added). Everything is HTML-encoded.</summary>
internal sealed class HtmlReportEngine : IReportEngine
{
    public string Format => "html";

    public string ContentType => "text/html; charset=utf-8";

    public string Extension => "html";

    public byte[] Render(ReportDefinition report, ReportDataset data, IReadOnlyDictionary<string, string?> parameters, DateTimeOffset generatedAt, string generatedBy)
    {
        static string E(string? s) => WebUtility.HtmlEncode(s ?? string.Empty);
        var right = report.Columns.Select(c => c.Type is ReportColumnType.Money or ReportColumnType.Number).ToArray();
        var sb = new StringBuilder();
        sb.Append("<!DOCTYPE html><html><head><meta charset=\"utf-8\"><title>").Append(E(report.Name)).Append("</title><style>")
          .Append("body{font-family:system-ui,sans-serif;font-size:12px;margin:24px}thead{display:table-header-group}tr{break-inside:avoid}table{border-collapse:collapse;width:100%}")
          .Append("th,td{border-bottom:1px solid #ddd;padding:4px 6px;text-align:left}td.n,th.n{text-align:right;font-variant-numeric:tabular-nums}")
          .Append("tfoot td{font-weight:600;border-top:2px solid #333}.meta{color:#555}</style></head><body><h1>").Append(E(report.Name)).Append("</h1>");
        sb.Append("<p class=\"meta\">").Append(E(string.Join(", ", parameters.Where(p => !string.IsNullOrEmpty(p.Value)).Select(p => $"{p.Key}: {p.Value}"))))
          .Append("<br>Generated ").Append(E(generatedAt.ToString("yyyy-MM-dd HH:mm 'UTC'", CultureInfo.InvariantCulture))).Append(" by ").Append(E(generatedBy)).Append("</p>");
        sb.Append("<table><thead><tr>");
        for (var i = 0; i < report.Columns.Count; i++)
        {
            sb.Append(right[i] ? "<th class=\"n\">" : "<th>").Append(E(report.Columns[i].Label)).Append("</th>");
        }

        sb.Append("</tr></thead><tbody>");
        foreach (var row in data.Rows)
        {
            Row(sb, row);
        }

        sb.Append("</tbody>");
        if (data.Totals is { } totals)
        {
            sb.Append("<tfoot>");
            Row(sb, totals);
            sb.Append("</tfoot>");
        }

        sb.Append("</table>");
        foreach (var note in data.Notes ?? [])
        {
            sb.Append("<p class=\"meta\">").Append(E(note)).Append("</p>");
        }

        sb.Append("</body></html>");
        return Encoding.UTF8.GetBytes(sb.ToString());

        void Row(StringBuilder sb, IReadOnlyList<object?> row)
        {
            sb.Append("<tr>");
            for (var i = 0; i < row.Count; i++)
            {
                sb.Append(right[i] ? "<td class=\"n\">" : "<td>").Append(WebUtility.HtmlEncode(Cell.Readable(row[i], report.Columns[i].Type))).Append("</td>");
            }

            sb.Append("</tr>");
        }
    }
}
