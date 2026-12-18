using Zen36.SharedKernel;

namespace Zen36.Modules.FixedAssets.Domain;

/// <summary>
/// Sale or write-off of an asset (approval per policy "fa.disposal"). Depreciation must be up to date to the month
/// before the disposal month; none is charged after it. The gain or loss is worked out when it posts.
/// </summary>
public sealed class AssetDisposal : FaDocument
{
    public const string RecordType = "fa.disposal";

    private AssetDisposal() { } // EF Core

    public Guid AssetId { get; private set; }

    public string AssetNumber { get; private set; } = string.Empty;

    public DateOnly DisposalDate { get; private set; }

    public decimal Proceeds { get; private set; }

    public string? ProceedsAccountCode { get; private set; }

    public string Reason { get; private set; } = string.Empty;

    /// <summary>Proceeds - net book value, set when posted.</summary>
    public decimal? GainOrLoss { get; private set; }

    public static Result<AssetDisposal> Create(string number, FixedAsset asset, DateOnly date, decimal proceeds, string? proceedsAccount, string reason, int decimals)
    {
        if (!asset.InService)
        {
            return FaErrors.AssetNotInService(asset.Number);
        }

        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > 200)
        {
            return FaErrors.NameRequired;
        }

        if (proceeds < 0 || decimal.Round(proceeds, decimals) != proceeds)
        {
            return FaErrors.ProceedsInvalid;
        }

        var account = string.IsNullOrWhiteSpace(proceedsAccount) ? null : proceedsAccount.Trim();
        if (proceeds > 0 && account is null)
        {
            return FaErrors.ProceedsAccountRequired;
        }

        var month = FixedAsset.FirstOfMonth(date);
        if (date < asset.AcquisitionDate || asset.DepreciatedToMonth > month)
        {
            return FaErrors.DisposalDateInvalid(asset.Number);
        }

        var dueThrough = month.AddMonths(-1);
        if (asset.Project(dueThrough, decimals).Count > 0)
        {
            return FaErrors.DepreciationDue(asset.Number, dueThrough);
        }

        return new AssetDisposal
        {
            Number = number,
            AssetId = asset.Id,
            AssetNumber = asset.Number,
            DisposalDate = date,
            Proceeds = proceeds,
            ProceedsAccountCode = proceeds > 0 ? account : null,
            Reason = reason.Trim(),
        };
    }

    public IReadOnlyList<(string Account, decimal Debit, decimal Credit)> JournalLines(FixedAsset asset) => asset.DisposalLines(Proceeds, ProceedsAccountCode);

    /// <summary>Applies the disposal to the asset once the journal is in the ledger.</summary>
    public Result Apply(FixedAsset asset)
    {
        GainOrLoss = Proceeds - asset.NetBookValue;
        return asset.MarkDisposed(DisposalDate);
    }

    public bool IsOpen => Status != Zen36.SharedKernel.Auditing.ApprovalStatus.Rejected && !IsPosted;
}
