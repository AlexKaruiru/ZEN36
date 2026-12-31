using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Zen36.Modules.Pos.Domain;

namespace Zen36.Modules.Pos.Infrastructure.Configurations;

// No-delete and freeze rules are hand-written SQL (db/postgres/migrations/pos/002_pos_guards.sql).
internal sealed class PaymentMethodConfiguration : IEntityTypeConfiguration<PaymentMethod>
{
    public void Configure(EntityTypeBuilder<PaymentMethod> b)
    {
        b.ToTable("payment_methods", t => t.HasCheckConstraint("ck_payment_methods_account", "(kind = 'Cash') = (account_code IS NULL)"));
        b.HasKey(x => x.Id);
        b.Property(x => x.Code).HasMaxLength(20).IsRequired();
        b.Property(x => x.Name).HasMaxLength(100).IsRequired();
        b.Property(x => x.Kind).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.AccountCode).HasMaxLength(20);
        b.HasIndex(x => x.Code).IsUnique();
    }
}

internal sealed class TillConfiguration : IEntityTypeConfiguration<Till>
{
    public void Configure(EntityTypeBuilder<Till> b)
    {
        b.ToTable("tills");
        b.HasKey(x => x.Id);
        b.Property(x => x.Code).HasMaxLength(20).IsRequired();
        b.Property(x => x.Name).HasMaxLength(100).IsRequired();
        b.Property(x => x.WarehouseCode).HasMaxLength(20).IsRequired();
        b.Property(x => x.CashAccountCode).HasMaxLength(20).IsRequired();
        b.HasIndex(x => x.Code).IsUnique();
    }
}

internal sealed class ShiftConfiguration : IEntityTypeConfiguration<Shift>
{
    public void Configure(EntityTypeBuilder<Shift> b)
    {
        b.ToTable("shifts", t =>
        {
            t.HasCheckConstraint("ck_shifts_float", "opening_float >= 0");
            t.HasCheckConstraint("ck_shifts_cash_moved", "cash_in >= 0 AND cash_out >= 0");
            t.HasCheckConstraint("ck_shifts_ended", "status <> 'Counting' OR ended_at IS NOT NULL");
            t.HasCheckConstraint("ck_shifts_closed", "(status = 'Closed') = (closed_at IS NOT NULL AND counted_cash IS NOT NULL AND expected_cash IS NOT NULL AND variance IS NOT NULL)");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Number).HasMaxLength(20).IsRequired();
        b.Property(x => x.TillCode).HasMaxLength(20).IsRequired();
        b.Property(x => x.Cashier).HasMaxLength(100).IsRequired();
        b.Property(x => x.OpeningFloat).HasPrecision(19, 4);
        b.Property(x => x.CashIn).HasPrecision(19, 4).HasDefaultValue(0m);
        b.Property(x => x.CashOut).HasPrecision(19, 4).HasDefaultValue(0m);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.ExpectedCash).HasPrecision(19, 4);
        b.Property(x => x.CountedCash).HasPrecision(19, 4);
        b.Property(x => x.Variance).HasPrecision(19, 4);
        b.Property(x => x.CloseNote).HasMaxLength(500);
        b.Property(x => x.StockIssueNumber).HasMaxLength(30);
        b.Property(x => x.PostingError).HasMaxLength(2000);
        b.HasIndex(x => x.Number).IsUnique();
        b.HasIndex(x => x.TillId).IsUnique().HasFilter("status = 'Open'"); // one open shift per till
        b.HasIndex(x => new { x.Status, x.Posted });
        b.HasOne<Till>().WithMany().HasForeignKey(x => x.TillId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class PosSaleConfiguration : IEntityTypeConfiguration<PosSale>
{
    public void Configure(EntityTypeBuilder<PosSale> b)
    {
        b.ToTable("sales", t => t.HasCheckConstraint("ck_sales_amounts", "total >= 0 AND change >= 0"));
        b.HasKey(x => x.Id);
        b.Property(x => x.Number).HasMaxLength(20).IsRequired();
        b.Property(x => x.ClientReference).HasMaxLength(100).IsRequired();
        b.Property(x => x.CustomerName).HasMaxLength(100);
        b.Property(x => x.Total).HasPrecision(19, 4);
        b.Property(x => x.Change).HasPrecision(19, 4);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.VoidReason).HasMaxLength(500);
        b.Ignore(x => x.CashTaken);
        b.HasIndex(x => x.Number).IsUnique();
        b.HasIndex(x => x.ClientReference).IsUnique();
        b.HasIndex(x => x.ShiftId);
        b.HasOne<Shift>().WithMany().HasForeignKey(x => x.ShiftId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.Lines).WithOne().HasForeignKey(l => l.SaleId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.Payments).WithOne().HasForeignKey(p => p.SaleId).OnDelete(DeleteBehavior.Restrict);
        b.Navigation(x => x.Lines).UsePropertyAccessMode(PropertyAccessMode.Field);
        b.Navigation(x => x.Payments).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class PosSaleLineConfiguration : IEntityTypeConfiguration<PosSaleLine>
{
    public void Configure(EntityTypeBuilder<PosSaleLine> b)
    {
        b.ToTable("sale_lines", t => t.HasCheckConstraint("ck_sale_lines_amounts", "quantity > 0 AND pack_size > 0 AND unit_price >= 0 AND net + tax = gross AND gross >= 0 AND discount >= 0 AND (discount = 0) = (offer_code IS NULL)"));
        b.Property(x => x.Id).ValueGeneratedNever(); // ids made in code: lines added to a saved parent are inserts
        b.HasKey(x => x.Id);
        b.Property(x => x.ItemCode).HasMaxLength(30).IsRequired();
        b.Property(x => x.Description).HasMaxLength(200).IsRequired();
        b.Property(x => x.Quantity).HasPrecision(19, 4);
        b.Property(x => x.UnitPrice).HasPrecision(19, 4);
        b.Property(x => x.Gross).HasPrecision(19, 4);
        b.Property(x => x.Net).HasPrecision(19, 4);
        b.Property(x => x.Tax).HasPrecision(19, 4);
        b.Property(x => x.TaxCode).HasMaxLength(20);
        b.Property(x => x.OutputTaxAccountCode).HasMaxLength(20);
        b.Property(x => x.Pack).HasMaxLength(20);
        b.Property(x => x.PackSize).HasPrecision(19, 4).HasDefaultValue(1m);
        b.Property(x => x.ListPrice).HasPrecision(19, 4);
        b.Property(x => x.Discount).HasPrecision(19, 4).HasDefaultValue(0m);
        b.Property(x => x.OfferCode).HasMaxLength(20);
        b.Property(x => x.OfferName).HasMaxLength(60);
        b.Ignore(x => x.Units);
        b.HasIndex(x => new { x.SaleId, x.LineNo }).IsUnique();
    }
}

internal sealed class PosPaymentConfiguration : IEntityTypeConfiguration<PosPayment>
{
    public void Configure(EntityTypeBuilder<PosPayment> b)
    {
        b.ToTable("sale_payments", t => t.HasCheckConstraint("ck_sale_payments_amount", "amount > 0"));
        b.Property(x => x.Id).ValueGeneratedNever(); // ids made in code: new rows on a tracked parent are inserts
        b.HasKey(x => x.Id);
        b.Property(x => x.MethodCode).HasMaxLength(20).IsRequired();
        b.Property(x => x.Kind).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.AccountCode).HasMaxLength(20);
        b.Property(x => x.Amount).HasPrecision(19, 4);
        b.Property(x => x.Reference).HasMaxLength(100);
        b.HasIndex(x => x.SaleId);
    }
}

internal sealed class HeldSaleConfiguration : IEntityTypeConfiguration<HeldSale>
{
    public void Configure(EntityTypeBuilder<HeldSale> b)
    {
        b.ToTable("held_sales", t => t.HasCheckConstraint("ck_held_sales_ended", "(status = 'Held') = (ended_shift_id IS NULL) AND (status = 'Held') = (ended_at IS NULL) AND (status = 'Held') = (ended_by IS NULL)"));
        b.HasKey(x => x.Id);
        b.Property(x => x.TillCode).HasMaxLength(20).IsRequired();
        b.Property(x => x.WarehouseCode).HasMaxLength(20).IsRequired();
        b.Property(x => x.ClientReference).HasMaxLength(100).IsRequired();
        b.Property(x => x.Note).HasMaxLength(100);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.EndedBy).HasMaxLength(100);
        b.HasIndex(x => x.ClientReference).IsUnique();
        b.HasIndex(x => new { x.WarehouseCode, x.Status });
        b.HasOne<Shift>().WithMany().HasForeignKey(x => x.ShiftId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Shift>().WithMany().HasForeignKey(x => x.EndedShiftId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.Lines).WithOne().HasForeignKey(l => l.HeldSaleId).OnDelete(DeleteBehavior.Restrict);
        b.Navigation(x => x.Lines).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class HeldSaleLineConfiguration : IEntityTypeConfiguration<HeldSaleLine>
{
    public void Configure(EntityTypeBuilder<HeldSaleLine> b)
    {
        b.ToTable("held_sale_lines", t => t.HasCheckConstraint("ck_held_sale_lines_amounts", "quantity > 0 AND unit_price >= 0"));
        b.Property(x => x.Id).ValueGeneratedNever(); // ids made in code: new rows on a tracked parent are inserts
        b.HasKey(x => x.Id);
        b.Property(x => x.ItemCode).HasMaxLength(30).IsRequired();
        b.Property(x => x.Pack).HasMaxLength(20);
        b.Property(x => x.Quantity).HasPrecision(19, 4);
        b.Property(x => x.UnitPrice).HasPrecision(19, 4);
        b.Property(x => x.TaxCode).HasMaxLength(20);
        b.HasIndex(x => new { x.HeldSaleId, x.LineNo }).IsUnique();
    }
}

internal sealed class CashReasonConfiguration : IEntityTypeConfiguration<CashReason>
{
    public void Configure(EntityTypeBuilder<CashReason> b)
    {
        b.ToTable("cash_reasons", t => t.HasCheckConstraint("ck_cash_reasons_limit", "\"limit\" > 0"));
        b.HasKey(x => x.Id);
        b.Property(x => x.Code).HasMaxLength(20).IsRequired();
        b.Property(x => x.Name).HasMaxLength(100).IsRequired();
        b.Property(x => x.Direction).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.AccountCode).HasMaxLength(20).IsRequired();
        b.Property(x => x.Limit).HasPrecision(19, 4);
        b.HasIndex(x => x.Code).IsUnique();
    }
}

internal sealed class CashMovementConfiguration : IEntityTypeConfiguration<CashMovement>
{
    public void Configure(EntityTypeBuilder<CashMovement> b)
    {
        b.ToTable("cash_movements", t => t.HasCheckConstraint("ck_cash_movements_amount", "amount > 0"));
        b.HasKey(x => x.Id);
        b.Property(x => x.ClientReference).HasMaxLength(100).IsRequired();
        b.Property(x => x.ReasonCode).HasMaxLength(20).IsRequired();
        b.Property(x => x.ReasonName).HasMaxLength(100).IsRequired();
        b.Property(x => x.Direction).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.AccountCode).HasMaxLength(20).IsRequired();
        b.Property(x => x.Amount).HasPrecision(19, 4);
        b.Property(x => x.Note).HasMaxLength(200);
        b.Property(x => x.VoidReason).HasMaxLength(500);
        b.Ignore(x => x.IsVoided);
        b.HasIndex(x => new { x.ShiftId, x.ClientReference }).IsUnique();
        b.HasOne<Shift>().WithMany().HasForeignKey(x => x.ShiftId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class PosDocumentCounterConfiguration : IEntityTypeConfiguration<PosDocumentCounter>
{
    public void Configure(EntityTypeBuilder<PosDocumentCounter> b)
    {
        b.ToTable("document_counters");
        b.HasKey(x => x.Series);
        b.Property(x => x.Series).HasMaxLength(30);
    }
}
