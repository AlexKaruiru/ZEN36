using Zen36.Modules.FixedAssets.Domain;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.FixedAssets.Application.Dtos;

// Shapes match contracts/openapi.yaml exactly. Change the contract first.
public sealed record ApprovalDecisionRequest(string? Remarks);

/// <summary>A GL account to choose from in asset forms.</summary>
public sealed record AssetAccountDto(string Code, string Name, string Type);

public sealed record AssetCategoryDto(
    Guid Id, string Code, string Name, DepreciationMethod Method, int? UsefulLifeMonths, decimal? AnnualRatePercent,
    string AssetAccountCode, string AccumulatedDepreciationAccountCode, string DepreciationExpenseAccountCode, string DisposalAccountCode, bool IsActive);

public sealed record CreateAssetCategoryRequest(
    string Code, string Name, DepreciationMethod Method, int? UsefulLifeMonths, decimal? AnnualRatePercent,
    string AssetAccountCode, string AccumulatedDepreciationAccountCode, string DepreciationExpenseAccountCode, string DisposalAccountCode);

public sealed record UpdateAssetCategoryRequest(
    string Name, DepreciationMethod Method, int? UsefulLifeMonths, decimal? AnnualRatePercent,
    string AssetAccountCode, string AccumulatedDepreciationAccountCode, string DepreciationExpenseAccountCode, string DisposalAccountCode);

public sealed record AssetTermsRequest(
    DateOnly AcquisitionDate, decimal Cost, decimal ResidualValue, string FundingAccountCode,
    DateOnly? DepreciationStartMonth, decimal OpeningAccumulatedDepreciation, DateOnly? DepreciatedToMonth);

public sealed record CreateAssetRequest(string CategoryCode, string Name, string? Description, string? Location, string? SerialNumber, AssetTermsRequest Terms);

public sealed record UpdateAssetDetailsRequest(string Name, string? Description, string? Location, string? SerialNumber);

public sealed record AssetDto(
    Guid Id, string Number, string Name, string? Description, string? Location, string? SerialNumber, string CategoryCode,
    DateOnly AcquisitionDate, decimal Cost, decimal ResidualValue, string FundingAccountCode,
    DepreciationMethod Method, int? UsefulLifeMonths, decimal? AnnualRatePercent, DateOnly DepreciationStartMonth,
    decimal AccumulatedDepreciation, decimal NetBookValue, DateOnly? DepreciatedToMonth, DateOnly? DisposedOn,
    ApprovalStatus Status, Guid? JournalId, string? PostingError, string? VerifiedBy, DateTimeOffset? VerifiedAt, string? VerifierRemarks, string? ChangedBy);

public sealed record ScheduleRowDto(DateOnly Month, decimal Charge, decimal Accumulated, decimal NetBookValue);

public sealed record DepreciationRunLineDto(Guid AssetId, string AssetNumber, string ExpenseAccountCode, string AccumulatedAccountCode, decimal Amount);

public sealed record DepreciationRunDto(
    Guid? Id, string Number, DateOnly Month, decimal Total, ApprovalStatus? Status, Guid? JournalId, string? PostingError,
    string? VerifiedBy, DateTimeOffset? VerifiedAt, string? VerifierRemarks, string? ChangedBy, IReadOnlyList<DepreciationRunLineDto> Lines);

public sealed record CreateDepreciationRunRequest(DateOnly Month);

public sealed record CreateDisposalRequest(Guid AssetId, DateOnly DisposalDate, decimal Proceeds, string? ProceedsAccountCode, string Reason);

public sealed record DisposalDto(
    Guid Id, string Number, Guid AssetId, string AssetNumber, DateOnly DisposalDate, decimal Proceeds, string? ProceedsAccountCode, string Reason,
    decimal? GainOrLoss, ApprovalStatus Status, Guid? JournalId, string? PostingError, string? VerifiedBy, DateTimeOffset? VerifiedAt, string? VerifierRemarks, string? ChangedBy);

public sealed record TransferAssetRequest(DateOnly Date, string? ToLocation, string? Reason);

public sealed record AssetTransferDto(Guid Id, DateOnly Date, string? FromLocation, string? ToLocation, string? Reason, string? CreatedBy, DateTimeOffset CreatedAt);

public sealed record CreateAdjustmentRequest(Guid AssetId, AdjustmentKind Kind, DateOnly Date, decimal Amount, string ContraAccountCode, string Reason);

public sealed record AdjustmentDto(
    Guid Id, string Number, Guid AssetId, string AssetNumber, AdjustmentKind Kind, DateOnly Date, decimal Amount, string ContraAccountCode, string Reason,
    ApprovalStatus Status, Guid? JournalId, string? PostingError, string? VerifiedBy, DateTimeOffset? VerifiedAt, string? VerifierRemarks, string? ChangedBy);

internal static class FaMappings
{
    public static AdjustmentDto ToDto(this AssetAdjustment a) => new(
        a.Id, a.Number, a.AssetId, a.AssetNumber, a.Kind, a.Date, a.Amount, a.ContraAccountCode, a.Reason,
        a.Status, a.JournalId, a.PostingError, a.VerifiedBy, a.VerifiedAt, a.VerifierRemarks, a.Maker);

    public static AssetTransferDto ToDto(this AssetTransfer t) => new(t.Id, t.Date, t.FromLocation, t.ToLocation, t.Reason, t.CreatedBy, t.CreatedAt);

    public static AssetCategoryDto ToDto(this AssetCategory c) => new(
        c.Id, c.Code, c.Name, c.Method, c.UsefulLifeMonths, c.AnnualRatePercent,
        c.AssetAccountCode, c.AccumulatedDepreciationAccountCode, c.DepreciationExpenseAccountCode, c.DisposalAccountCode, c.IsActive);

    public static AssetDto ToDto(this FixedAsset a) => new(
        a.Id, a.Number, a.Name, a.Description, a.Location, a.SerialNumber, a.CategoryCode, a.AcquisitionDate, a.Cost, a.ResidualValue,
        a.FundingAccountCode, a.Method, a.UsefulLifeMonths, a.AnnualRatePercent, a.DepreciationStartMonth, a.AccumulatedDepreciation,
        a.NetBookValue, a.DepreciatedToMonth, a.DisposedOn, a.Status, a.JournalId, a.PostingError, a.VerifiedBy, a.VerifiedAt, a.VerifierRemarks, a.Maker);

    public static DepreciationRunDto ToDto(this DepreciationRun r, bool preview = false) => new(
        preview ? null : r.Id, r.Number, r.Month, r.Total, preview ? null : r.Status, r.JournalId, r.PostingError, r.VerifiedBy, r.VerifiedAt, r.VerifierRemarks, r.Maker,
        r.Lines.Select(l => new DepreciationRunLineDto(l.AssetId, l.AssetNumber, l.ExpenseAccountCode, l.AccumulatedAccountCode, l.Amount)).ToList());

    public static DisposalDto ToDto(this AssetDisposal d) => new(
        d.Id, d.Number, d.AssetId, d.AssetNumber, d.DisposalDate, d.Proceeds, d.ProceedsAccountCode, d.Reason, d.GainOrLoss,
        d.Status, d.JournalId, d.PostingError, d.VerifiedBy, d.VerifiedAt, d.VerifierRemarks, d.Maker);

    public static AssetTerms ToTerms(this AssetTermsRequest t) =>
        new(t.AcquisitionDate, t.Cost, t.ResidualValue, t.FundingAccountCode, t.DepreciationStartMonth, t.OpeningAccumulatedDepreciation, t.DepreciatedToMonth);
}
