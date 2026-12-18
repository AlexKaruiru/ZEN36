using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.FixedAssets.Domain;

/// <summary>
/// One month's depreciation for every asset in service (approval per policy "fa.depreciation_run"). Runs go month by
/// month. An asset that missed months (e.g. registered late) is caught up in the run, charged in that month's journal.
/// Journal (dated the month end): Dr depreciation expense, Cr accumulated depreciation, grouped per account pair.
/// </summary>
public sealed class DepreciationRun : FaDocument
{
    public const string RecordType = "fa.depreciation_run";

    private readonly List<DepreciationRunLine> _lines = [];

    private DepreciationRun() { } // EF Core

    public DateOnly Month { get; private set; }

    public decimal Total { get; private set; }

    public IReadOnlyList<DepreciationRunLine> Lines => _lines;

    public DateOnly JournalDate => Month.AddMonths(1).AddDays(-1);

    public static Result<DepreciationRun> Create(DateOnly month, IEnumerable<FixedAsset> assets, int decimals)
    {
        if (month.Day != 1)
        {
            return FaErrors.MonthInvalid;
        }

        var run = new DepreciationRun { Month = month, Number = $"DEP-{month:yyyy-MM}" };
        foreach (var asset in assets.Where(a => a.InService).OrderBy(a => a.Number, StringComparer.Ordinal))
        {
            var charge = asset.Project(month, decimals).Sum(r => r.Charge);
            if (charge > 0)
            {
                run._lines.Add(new DepreciationRunLine(asset, charge));
            }
        }

        if (run._lines.Count == 0)
        {
            return FaErrors.NothingToDepreciate(month);
        }

        run.Total = run._lines.Sum(l => l.Amount);
        return run;
    }

    public IReadOnlyList<(string Account, decimal Debit, decimal Credit)> JournalLines() =>
    [
        .. _lines.GroupBy(l => l.ExpenseAccountCode).OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => (g.Key, g.Sum(l => l.Amount), 0m)),
        .. _lines.GroupBy(l => l.AccumulatedAccountCode).OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => (g.Key, 0m, g.Sum(l => l.Amount))),
    ];

    /// <summary>Whether this run still blocks the next run and disposals (not rejected, not yet posted).</summary>
    public bool IsOpen => Status != ApprovalStatus.Rejected && !IsPosted;
}

public sealed class DepreciationRunLine : Entity
{
    private DepreciationRunLine() { } // EF Core

    internal DepreciationRunLine(FixedAsset asset, decimal amount)
    {
        AssetId = asset.Id;
        AssetNumber = asset.Number;
        ExpenseAccountCode = asset.DepreciationExpenseAccountCode;
        AccumulatedAccountCode = asset.AccumulatedDepreciationAccountCode;
        Amount = amount;
    }

    public Guid RunId { get; private set; }

    public Guid AssetId { get; private set; }

    public string AssetNumber { get; private set; } = string.Empty;

    public string ExpenseAccountCode { get; private set; } = string.Empty;

    public string AccumulatedAccountCode { get; private set; } = string.Empty;

    public decimal Amount { get; private set; }
}
