using Zen36.SharedKernel;

namespace Zen36.Modules.FixedAssets.Domain;

/// <summary>One month of a depreciation projection.</summary>
public sealed record ScheduleRow(DateOnly Month, decimal Charge, decimal Accumulated, decimal NetBookValue);

/// <summary>Terms for a new asset, or for correcting one before it is posted.</summary>
public sealed record AssetTerms(
    DateOnly AcquisitionDate,
    decimal Cost,
    decimal ResidualValue,
    string FundingAccountCode,
    DateOnly? DepreciationStartMonth,
    decimal OpeningAccumulatedDepreciation,
    DateOnly? DepreciatedToMonth);

/// <summary>
/// An asset in the register. Life: created (approval per policy "fa.asset") → posted (Dr asset cost, Cr funding
/// account; an existing asset taken on with opening depreciation also credits accumulated depreciation) → in
/// service, depreciated by monthly runs → disposed. Depreciation is charged for the full month from
/// <see cref="DepreciationStartMonth"/> (default: the acquisition month); none in months after disposal.
/// </summary>
public sealed class FixedAsset : FaDocument
{
    public const string RecordType = "fa.asset";

    private FixedAsset() { } // EF Core

    public string Name { get; private set; } = string.Empty;

    public string? Description { get; private set; }

    public string? Location { get; private set; }

    public string? SerialNumber { get; private set; }

    public Guid CategoryId { get; private set; }

    public string CategoryCode { get; private set; } = string.Empty;

    public DateOnly AcquisitionDate { get; private set; }

    public decimal Cost { get; private set; }

    public decimal ResidualValue { get; private set; }

    public string FundingAccountCode { get; private set; } = string.Empty;

    public DepreciationMethod Method { get; private set; }

    public int? UsefulLifeMonths { get; private set; }

    public decimal? AnnualRatePercent { get; private set; }

    public string AssetAccountCode { get; private set; } = string.Empty;

    public string AccumulatedDepreciationAccountCode { get; private set; } = string.Empty;

    public string DepreciationExpenseAccountCode { get; private set; } = string.Empty;

    public string DisposalAccountCode { get; private set; } = string.Empty;

    public DateOnly DepreciationStartMonth { get; private set; }

    public decimal OpeningAccumulatedDepreciation { get; private set; }

    public decimal AccumulatedDepreciation { get; private set; }

    /// <summary>Last month depreciation was charged for (null = none yet).</summary>
    public DateOnly? DepreciatedToMonth { get; private set; }

    public DateOnly? DisposedOn { get; private set; }

    /// <summary>
    /// Set by a posted addition, revaluation or impairment: from this month straight line spreads what is left to
    /// depreciate (cost - residual - <see cref="RebaseAccumulated"/>) over the months of life still left.
    /// </summary>
    public DateOnly? RebaseMonth { get; private set; }

    public decimal RebaseAccumulated { get; private set; }

    public decimal NetBookValue => Cost - AccumulatedDepreciation;

    public bool IsDisposed => DisposedOn is not null;

    public bool InService => IsPosted && !IsDisposed;

    public static Result<FixedAsset> Create(
        string number, AssetCategory category, string name, string? description, string? location, string? serialNumber, AssetTerms terms, int decimals)
    {
        if (!category.IsActive)
        {
            return FaErrors.CategoryInactive(category.Code);
        }

        var asset = new FixedAsset
        {
            Number = number,
            CategoryId = category.Id,
            CategoryCode = category.Code,
            Method = category.Method,
            UsefulLifeMonths = category.UsefulLifeMonths,
            AnnualRatePercent = category.AnnualRatePercent,
            AssetAccountCode = category.AssetAccountCode,
            AccumulatedDepreciationAccountCode = category.AccumulatedDepreciationAccountCode,
            DepreciationExpenseAccountCode = category.DepreciationExpenseAccountCode,
            DisposalAccountCode = category.DisposalAccountCode,
        };

        var details = asset.UpdateDetails(name, description, location, serialNumber);
        if (details.IsFailure)
        {
            return details.Error;
        }

        var set = asset.SetTerms(terms, decimals);
        return set.IsFailure ? set.Error : asset;
    }

    /// <summary>Name, description, location and serial number: no approval needed, any time before disposal.</summary>
    public Result UpdateDetails(string name, string? description, string? location, string? serialNumber)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 200 || description?.Length > 500 || location?.Length > 100 || serialNumber?.Length > 100)
        {
            return FaErrors.NameRequired;
        }

        Name = name.Trim();
        Description = Clean(description);
        Location = Clean(location);
        SerialNumber = Clean(serialNumber);
        return Result.Success();
    }

    /// <summary>Changes cost and dates before the asset is posted; it needs approval again.</summary>
    public Result Correct(AssetTerms terms, int decimals)
    {
        if (IsPosted)
        {
            return FaErrors.AssetAlreadyPosted(Number);
        }

        var set = SetTerms(terms, decimals);
        if (set.IsSuccess)
        {
            MarkEdited();
        }

        return set;
    }

    /// <summary>Acquisition journal: Dr asset cost; Cr accumulated depreciation (opening, if any); Cr funding account for the rest.</summary>
    public IReadOnlyList<(string Account, decimal Debit, decimal Credit)> AcquisitionLines()
    {
        var lines = new List<(string, decimal, decimal)> { (AssetAccountCode, Cost, 0m) };
        if (OpeningAccumulatedDepreciation > 0)
        {
            lines.Add((AccumulatedDepreciationAccountCode, 0m, OpeningAccumulatedDepreciation));
        }

        if (Cost - OpeningAccumulatedDepreciation > 0)
        {
            lines.Add((FundingAccountCode, 0m, Cost - OpeningAccumulatedDepreciation));
        }

        return lines;
    }

    /// <summary>Depreciation not yet charged, month by month, up to and including <paramref name="through"/>.</summary>
    public IReadOnlyList<ScheduleRow> Project(DateOnly through, int decimals)
    {
        var rows = new List<ScheduleRow>();
        if (IsDisposed)
        {
            return rows;
        }

        var month = DepreciatedToMonth?.AddMonths(1) ?? DepreciationStartMonth;
        if (month < DepreciationStartMonth)
        {
            month = DepreciationStartMonth;
        }

        var depreciable = Cost - ResidualValue;
        var accumulated = AccumulatedDepreciation;
        while (month <= through && accumulated < depreciable)
        {
            var remaining = depreciable - accumulated;
            decimal charge;
            if (Method == DepreciationMethod.StraightLine)
            {
                var life = UsefulLifeMonths!.Value;
                var index = MonthsBetween(DepreciationStartMonth, month);
                var monthly = RebaseMonth is { } rebase
                    ? decimal.Round((depreciable - RebaseAccumulated) / Math.Max(1, life - MonthsBetween(DepreciationStartMonth, rebase)), decimals, MidpointRounding.AwayFromZero)
                    : decimal.Round(depreciable / life, decimals, MidpointRounding.AwayFromZero);
                charge = index >= life - 1 ? remaining : Math.Min(monthly, remaining);
            }
            else
            {
                var monthly = decimal.Round((Cost - accumulated) * AnnualRatePercent!.Value / 1200m, decimals, MidpointRounding.AwayFromZero);
                charge = Math.Min(monthly, remaining);
            }

            if (charge <= 0)
            {
                break; // reducing balance has rounded down to nothing
            }

            accumulated += charge;
            rows.Add(new ScheduleRow(month, charge, accumulated, Cost - accumulated));
            month = month.AddMonths(1);
        }

        return rows;
    }

    public Result ApplyDepreciation(DateOnly month, decimal amount)
    {
        if (!InService)
        {
            return FaErrors.AssetNotInService(Number);
        }

        if (amount < 0 || AccumulatedDepreciation + amount > Cost - ResidualValue)
        {
            return FaErrors.DepreciationTooLarge(Number);
        }

        AccumulatedDepreciation += amount;
        DepreciatedToMonth = month;
        return Result.Success();
    }

    /// <summary>
    /// Disposal journal: Dr accumulated depreciation, Dr proceeds account, Cr asset cost; the gain (Cr) or loss (Dr)
    /// on the disposal account. Gain = proceeds - net book value.
    /// </summary>
    public IReadOnlyList<(string Account, decimal Debit, decimal Credit)> DisposalLines(decimal proceeds, string? proceedsAccount)
    {
        var lines = new List<(string, decimal, decimal)>();
        if (AccumulatedDepreciation > 0)
        {
            lines.Add((AccumulatedDepreciationAccountCode, AccumulatedDepreciation, 0m));
        }

        if (proceeds > 0)
        {
            lines.Add((proceedsAccount!, proceeds, 0m));
        }

        lines.Add((AssetAccountCode, 0m, Cost));
        var gain = proceeds - NetBookValue;
        if (gain > 0)
        {
            lines.Add((DisposalAccountCode, 0m, gain));
        }
        else if (gain < 0)
        {
            lines.Add((DisposalAccountCode, -gain, 0m));
        }

        return lines;
    }

    /// <summary>
    /// Addition and revaluation raise the cost; impairment adds to accumulated depreciation (and impairment), never
    /// below the residual value. Depreciation from <paramref name="month"/> on is re-spread (see <see cref="RebaseMonth"/>).
    /// </summary>
    public Result ApplyAdjustment(AdjustmentKind kind, decimal amount, DateOnly month)
    {
        if (!InService)
        {
            return FaErrors.AssetNotInService(Number);
        }

        if (amount <= 0 || (kind == AdjustmentKind.Impairment && amount > NetBookValue - ResidualValue))
        {
            return FaErrors.AdjustmentAmountInvalid(Number);
        }

        if (kind == AdjustmentKind.Impairment)
        {
            AccumulatedDepreciation += amount;
        }
        else
        {
            Cost += amount;
        }

        RebaseMonth = month < DepreciationStartMonth ? DepreciationStartMonth : month;
        RebaseAccumulated = AccumulatedDepreciation;
        return Result.Success();
    }

    /// <summary>Moves the asset; returns where it was. The service writes the transfer history row.</summary>
    public Result<string?> MoveTo(string? location)
    {
        if (IsDisposed)
        {
            return FaErrors.AssetNotInService(Number);
        }

        var to = Clean(location);
        if (to?.Length > 100 || to == Location)
        {
            return FaErrors.TransferInvalid(Number);
        }

        var from = Location;
        Location = to;
        return from;
    }

    public Result MarkDisposed(DateOnly date)
    {
        if (!InService)
        {
            return FaErrors.AssetNotInService(Number);
        }

        DisposedOn = date;
        return Result.Success();
    }

    public static int MonthsBetween(DateOnly from, DateOnly to) => ((to.Year - from.Year) * 12) + to.Month - from.Month;

    public static DateOnly FirstOfMonth(DateOnly date) => new(date.Year, date.Month, 1);

    private Result SetTerms(AssetTerms t, int decimals)
    {
        if (t.Cost <= 0 || t.ResidualValue < 0 || t.ResidualValue >= t.Cost || t.OpeningAccumulatedDepreciation < 0
            || t.OpeningAccumulatedDepreciation > t.Cost - t.ResidualValue
            || !Fits(t.Cost, decimals) || !Fits(t.ResidualValue, decimals) || !Fits(t.OpeningAccumulatedDepreciation, decimals))
        {
            return FaErrors.AssetAmountsInvalid;
        }

        var start = t.DepreciationStartMonth ?? FirstOfMonth(t.AcquisitionDate);
        var takenOn = t.OpeningAccumulatedDepreciation > 0;
        if (start.Day != 1 || start < FirstOfMonth(t.AcquisitionDate) || takenOn != t.DepreciatedToMonth.HasValue
            || t.DepreciatedToMonth is { } to && (to.Day != 1 || to < start))
        {
            return FaErrors.AssetDatesInvalid;
        }

        if (string.IsNullOrWhiteSpace(t.FundingAccountCode) || t.FundingAccountCode.Trim().Length > 20)
        {
            return FaErrors.FundingAccountRequired;
        }

        AcquisitionDate = t.AcquisitionDate;
        Cost = t.Cost;
        ResidualValue = t.ResidualValue;
        FundingAccountCode = t.FundingAccountCode.Trim();
        DepreciationStartMonth = start;
        OpeningAccumulatedDepreciation = t.OpeningAccumulatedDepreciation;
        AccumulatedDepreciation = t.OpeningAccumulatedDepreciation;
        DepreciatedToMonth = t.DepreciatedToMonth;
        return Result.Success();
    }

    private static bool Fits(decimal amount, int decimals) => decimal.Round(amount, decimals) == amount;

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
