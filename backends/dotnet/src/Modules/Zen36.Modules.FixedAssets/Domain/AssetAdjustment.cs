using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.FixedAssets.Domain;

public enum AdjustmentKind
{
    /// <summary>Capital improvement: Dr asset cost, Cr the funding account (bank, payables).</summary>
    Addition,

    /// <summary>Revaluation up: Dr asset cost, Cr revaluation reserve (equity).</summary>
    Revaluation,

    /// <summary>Impairment (write-down): Dr impairment expense, Cr accumulated depreciation and impairment.</summary>
    Impairment,
}

/// <summary>
/// Changes a posted asset's value (approval per policy "fa.adjustment"). Depreciation must be charged up to the month
/// before, so the new value is re-spread from that month on. One open adjustment per asset; none while a run is open.
/// </summary>
public sealed class AssetAdjustment : FaDocument
{
    public const string RecordType = "fa.adjustment";

    private AssetAdjustment() { } // EF Core

    public Guid AssetId { get; private set; }

    public string AssetNumber { get; private set; } = string.Empty;

    public AdjustmentKind Kind { get; private set; }

    public DateOnly Date { get; private set; }

    public decimal Amount { get; private set; }

    public string ContraAccountCode { get; private set; } = string.Empty;

    public string Reason { get; private set; } = string.Empty;

    public bool IsOpen => Status != ApprovalStatus.Rejected && !IsPosted;

    public static Result<AssetAdjustment> Create(
        string number, FixedAsset asset, AdjustmentKind kind, DateOnly date, decimal amount, string contraAccount, string reason, int decimals)
    {
        if (!asset.InService)
        {
            return FaErrors.AssetNotInService(asset.Number);
        }

        if (string.IsNullOrWhiteSpace(contraAccount) || contraAccount.Trim().Length > 20 || string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > 200)
        {
            return FaErrors.AdjustmentFieldsRequired;
        }

        if (amount <= 0 || decimal.Round(amount, decimals) != amount ||
            (kind == AdjustmentKind.Impairment && amount > asset.NetBookValue - asset.ResidualValue))
        {
            return FaErrors.AdjustmentAmountInvalid(asset.Number);
        }

        var month = FixedAsset.FirstOfMonth(date);
        if (date < asset.AcquisitionDate || asset.DepreciatedToMonth >= month)
        {
            return FaErrors.AdjustmentDateInvalid(asset.Number);
        }

        var dueThrough = month.AddMonths(-1);
        if (asset.Project(dueThrough, decimals).Count > 0)
        {
            return FaErrors.DepreciationDue(asset.Number, dueThrough);
        }

        return new AssetAdjustment
        {
            Number = number,
            AssetId = asset.Id,
            AssetNumber = asset.Number,
            Kind = kind,
            Date = date,
            Amount = amount,
            ContraAccountCode = contraAccount.Trim(),
            Reason = reason.Trim(),
        };
    }

    public IReadOnlyList<(string Account, decimal Debit, decimal Credit)> JournalLines(FixedAsset asset) => Kind == AdjustmentKind.Impairment
        ? [(ContraAccountCode, Amount, 0m), (asset.AccumulatedDepreciationAccountCode, 0m, Amount)]
        : [(asset.AssetAccountCode, Amount, 0m), (ContraAccountCode, 0m, Amount)];

    /// <summary>Applies the change to the asset once the journal is in the ledger.</summary>
    public Result Apply(FixedAsset asset) => asset.ApplyAdjustment(Kind, Amount, FixedAsset.FirstOfMonth(Date));
}

/// <summary>Location history: one row per move. Written once; no journal (the value does not change).</summary>
public sealed class AssetTransfer : AuditableEntity
{
    private AssetTransfer() { } // EF Core

    public AssetTransfer(FixedAsset asset, string? fromLocation, DateOnly date, string? reason)
    {
        AssetId = asset.Id;
        FromLocation = fromLocation;
        ToLocation = asset.Location;
        Date = date;
        Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
    }

    public Guid AssetId { get; private set; }

    public string? FromLocation { get; private set; }

    public string? ToLocation { get; private set; }

    public DateOnly Date { get; private set; }

    public string? Reason { get; private set; }
}
