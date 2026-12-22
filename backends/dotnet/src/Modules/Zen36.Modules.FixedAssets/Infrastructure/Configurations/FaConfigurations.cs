using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Zen36.Modules.FixedAssets.Domain;

namespace Zen36.Modules.FixedAssets.Infrastructure.Configurations;

// Freeze and no-delete triggers are hand-written SQL (db/postgres/migrations/fa/002_fa_guards.sql).
internal sealed class AssetCategoryConfiguration : IEntityTypeConfiguration<AssetCategory>
{
    public void Configure(EntityTypeBuilder<AssetCategory> b)
    {
        b.ToTable("asset_categories", t => t.HasCheckConstraint(
            "ck_asset_categories_terms",
            "(method = 'StraightLine' AND useful_life_months BETWEEN 1 AND 1200 AND annual_rate_percent IS NULL) OR " +
            "(method = 'ReducingBalance' AND annual_rate_percent > 0 AND annual_rate_percent <= 100 AND useful_life_months IS NULL)"));
        b.HasKey(x => x.Id);
        b.Property(x => x.Code).HasMaxLength(AssetCategory.CodeMaxLength).IsRequired();
        b.Property(x => x.Name).HasMaxLength(200).IsRequired();
        b.Property(x => x.Method).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.AnnualRatePercent).HasPrecision(7, 4);
        b.Property(x => x.AssetAccountCode).HasMaxLength(20).IsRequired();
        b.Property(x => x.AccumulatedDepreciationAccountCode).HasMaxLength(20).IsRequired();
        b.Property(x => x.DepreciationExpenseAccountCode).HasMaxLength(20).IsRequired();
        b.Property(x => x.DisposalAccountCode).HasMaxLength(20).IsRequired();
        b.HasIndex(x => x.Code).IsUnique();
    }
}

internal sealed class FixedAssetConfiguration : IEntityTypeConfiguration<FixedAsset>
{
    public void Configure(EntityTypeBuilder<FixedAsset> b)
    {
        b.ToTable("assets", t =>
        {
            t.HasCheckConstraint("ck_assets_amounts", "cost > 0 AND residual_value >= 0 AND residual_value < cost AND accumulated_depreciation >= 0 AND accumulated_depreciation <= cost - residual_value");
            t.HasCheckConstraint("ck_assets_start", "EXTRACT(DAY FROM depreciation_start_month) = 1");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Number).HasMaxLength(20).IsRequired();
        b.Property(x => x.Name).HasMaxLength(200).IsRequired();
        b.Property(x => x.Description).HasMaxLength(500);
        b.Property(x => x.Location).HasMaxLength(100);
        b.Property(x => x.SerialNumber).HasMaxLength(100);
        b.Property(x => x.CategoryCode).HasMaxLength(AssetCategory.CodeMaxLength).IsRequired();
        b.Property(x => x.Cost).HasPrecision(19, 4);
        b.Property(x => x.ResidualValue).HasPrecision(19, 4);
        b.Property(x => x.OpeningAccumulatedDepreciation).HasPrecision(19, 4);
        b.Property(x => x.AccumulatedDepreciation).HasPrecision(19, 4);
        b.Property(x => x.AnnualRatePercent).HasPrecision(7, 4);
        b.Property(x => x.Method).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.FundingAccountCode).HasMaxLength(20).IsRequired();
        b.Property(x => x.AssetAccountCode).HasMaxLength(20).IsRequired();
        b.Property(x => x.AccumulatedDepreciationAccountCode).HasMaxLength(20).IsRequired();
        b.Property(x => x.DepreciationExpenseAccountCode).HasMaxLength(20).IsRequired();
        b.Property(x => x.DisposalAccountCode).HasMaxLength(20).IsRequired();
        b.Property(x => x.PostingError).HasMaxLength(FaDocument.PostingErrorMaxLength);
        b.Property(x => x.RebaseAccumulated).HasPrecision(19, 4);
        b.Ignore(x => x.NetBookValue);
        b.Ignore(x => x.IsDisposed);
        b.Ignore(x => x.InService);
        b.Ignore(x => x.IsPosted);
        b.Ignore(x => x.ReadyToPost);
        b.HasIndex(x => x.Number).IsUnique();
        b.HasIndex(x => x.CategoryId);
        b.HasOne<AssetCategory>().WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class DepreciationRunConfiguration : IEntityTypeConfiguration<DepreciationRun>
{
    public void Configure(EntityTypeBuilder<DepreciationRun> b)
    {
        b.ToTable("depreciation_runs", t => t.HasCheckConstraint("ck_depreciation_runs_month", "EXTRACT(DAY FROM month) = 1 AND total > 0"));
        b.HasKey(x => x.Id);
        b.Property(x => x.Number).HasMaxLength(20).IsRequired();
        b.Property(x => x.Total).HasPrecision(19, 4);
        b.Property(x => x.PostingError).HasMaxLength(FaDocument.PostingErrorMaxLength);
        b.Ignore(x => x.IsPosted);
        b.Ignore(x => x.ReadyToPost);
        b.Ignore(x => x.IsOpen);
        b.Ignore(x => x.JournalDate);

        // One live run per month; a rejected run frees the month for a new one.
        b.HasIndex(x => x.Month).IsUnique().HasFilter("status <> 'Rejected'");
        b.HasMany(x => x.Lines).WithOne().HasForeignKey(l => l.RunId).OnDelete(DeleteBehavior.Cascade);
        b.Navigation(x => x.Lines).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class DepreciationRunLineConfiguration : IEntityTypeConfiguration<DepreciationRunLine>
{
    public void Configure(EntityTypeBuilder<DepreciationRunLine> b)
    {
        b.ToTable("depreciation_run_lines", t => t.HasCheckConstraint("ck_depreciation_run_lines_amount", "amount > 0"));
        b.Property(x => x.Id).ValueGeneratedNever(); // ids made in code: lines added to a saved parent are inserts
        b.HasKey(x => x.Id);
        b.Property(x => x.AssetNumber).HasMaxLength(20).IsRequired();
        b.Property(x => x.ExpenseAccountCode).HasMaxLength(20).IsRequired();
        b.Property(x => x.AccumulatedAccountCode).HasMaxLength(20).IsRequired();
        b.Property(x => x.Amount).HasPrecision(19, 4);
        b.HasIndex(x => new { x.RunId, x.AssetId }).IsUnique();
        b.HasIndex(x => x.AssetId);
        b.HasOne<FixedAsset>().WithMany().HasForeignKey(x => x.AssetId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class AssetDisposalConfiguration : IEntityTypeConfiguration<AssetDisposal>
{
    public void Configure(EntityTypeBuilder<AssetDisposal> b)
    {
        b.ToTable("disposals", t => t.HasCheckConstraint(
            "ck_disposals_proceeds", "proceeds >= 0 AND (proceeds = 0 OR proceeds_account_code IS NOT NULL)"));
        b.HasKey(x => x.Id);
        b.Property(x => x.Number).HasMaxLength(20).IsRequired();
        b.Property(x => x.AssetNumber).HasMaxLength(20).IsRequired();
        b.Property(x => x.Proceeds).HasPrecision(19, 4);
        b.Property(x => x.GainOrLoss).HasPrecision(19, 4);
        b.Property(x => x.ProceedsAccountCode).HasMaxLength(20);
        b.Property(x => x.Reason).HasMaxLength(200).IsRequired();
        b.Property(x => x.PostingError).HasMaxLength(FaDocument.PostingErrorMaxLength);
        b.Ignore(x => x.IsPosted);
        b.Ignore(x => x.ReadyToPost);
        b.Ignore(x => x.IsOpen);
        b.HasIndex(x => x.Number).IsUnique();

        // At most one live disposal per asset.
        b.HasIndex(x => x.AssetId).IsUnique().HasFilter("status <> 'Rejected'");
        b.HasOne<FixedAsset>().WithMany().HasForeignKey(x => x.AssetId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class AssetAdjustmentConfiguration : IEntityTypeConfiguration<AssetAdjustment>
{
    public void Configure(EntityTypeBuilder<AssetAdjustment> b)
    {
        b.ToTable("adjustments", t => t.HasCheckConstraint("ck_adjustments_amount", "amount > 0"));
        b.HasKey(x => x.Id);
        b.Property(x => x.Number).HasMaxLength(20).IsRequired();
        b.Property(x => x.AssetNumber).HasMaxLength(20).IsRequired();
        b.Property(x => x.Kind).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Amount).HasPrecision(19, 4);
        b.Property(x => x.ContraAccountCode).HasMaxLength(20).IsRequired();
        b.Property(x => x.Reason).HasMaxLength(200).IsRequired();
        b.Property(x => x.PostingError).HasMaxLength(FaDocument.PostingErrorMaxLength);
        b.Ignore(x => x.IsPosted);
        b.Ignore(x => x.ReadyToPost);
        b.Ignore(x => x.IsOpen);
        b.HasIndex(x => x.Number).IsUnique();
        b.HasIndex(x => x.AssetId);
        b.HasOne<FixedAsset>().WithMany().HasForeignKey(x => x.AssetId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class AssetTransferConfiguration : IEntityTypeConfiguration<AssetTransfer>
{
    public void Configure(EntityTypeBuilder<AssetTransfer> b)
    {
        b.ToTable("transfers");
        b.HasKey(x => x.Id);
        b.Property(x => x.FromLocation).HasMaxLength(100);
        b.Property(x => x.ToLocation).HasMaxLength(100);
        b.Property(x => x.Reason).HasMaxLength(200);
        b.HasIndex(x => new { x.AssetId, x.Date });
        b.HasOne<FixedAsset>().WithMany().HasForeignKey(x => x.AssetId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class FaDocumentCounterConfiguration : IEntityTypeConfiguration<FaDocumentCounter>
{
    public void Configure(EntityTypeBuilder<FaDocumentCounter> b)
    {
        b.ToTable("document_counters");
        b.HasKey(x => x.Series);
        b.Property(x => x.Series).HasMaxLength(30);
    }
}
