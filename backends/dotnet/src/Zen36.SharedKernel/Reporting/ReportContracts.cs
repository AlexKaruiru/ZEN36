namespace Zen36.SharedKernel.Reporting;

// Any module declares its reports by registering an IReportSource. The rpt module finds every registered source, so a
// module that is switched off has no reports in the catalogue. Sources return data only; layout and file formats belong
// to rpt's engines (plan.md section 11: data is separate from layout).

public enum ReportParameterType
{
    Date,
    Text,
    Number,
    Boolean,
}

public enum ReportColumnType
{
    Text,
    Number,
    Money,
    Date,
}

public sealed record ReportParameter(string Name, string Label, ReportParameterType Type, bool Required = false);

public sealed record ReportColumn(string Key, string Label, ReportColumnType Type = ReportColumnType.Text);

/// <summary>Code is "module.name" (e.g. fin.trial_balance); Permission must be one of the module's permissions.</summary>
public sealed record ReportDefinition(
    string Code,
    string Name,
    string Module,
    string Permission,
    string Description,
    IReadOnlyList<ReportParameter> Parameters,
    IReadOnlyList<ReportColumn> Columns);

/// <summary>Rows (and Totals) hold one value per column, in column order.</summary>
public sealed record ReportDataset(IReadOnlyList<IReadOnlyList<object?>> Rows, IReadOnlyList<object?>? Totals = null, IReadOnlyList<string>? Notes = null);

/// <summary>Parameter values already checked and converted by rpt (dates resolved, numbers parsed).</summary>
public sealed class ReportArgs(IReadOnlyDictionary<string, object?> values)
{
    public IReadOnlyDictionary<string, object?> Values => values;

    public DateOnly? Date(string name) => values.TryGetValue(name, out var v) ? v as DateOnly? : null;

    public string? Text(string name) => values.TryGetValue(name, out var v) ? v as string : null;

    public decimal? Number(string name) => values.TryGetValue(name, out var v) ? v as decimal? : null;

    public bool? Flag(string name) => values.TryGetValue(name, out var v) ? v as bool? : null;
}

public interface IReportSource
{
    IReadOnlyList<ReportDefinition> Reports { get; }

    Task<Result<ReportDataset>> RunAsync(string code, ReportArgs args, CancellationToken cancellationToken);
}
