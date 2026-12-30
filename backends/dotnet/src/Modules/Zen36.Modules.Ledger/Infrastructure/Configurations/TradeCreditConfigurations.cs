using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Zen36.Modules.Ledger.Domain;

namespace Zen36.Modules.Ledger.Infrastructure.Configurations;

// The triggers that keep posted ones as they are: db/postgres/migrations/ledger/024_trade_credit_guards.sql.
internal sealed class TradeNoteConfiguration : IEntityTypeConfiguration<TradeNote>
{
    public void Configure(EntityTypeBuilder<TradeNote> b)
    {
        b.ToTable("trade_notes", t =>
        {
            t.HasCheckConstraint("ck_trade_notes_totals", "gross_total = net_total + tax_total AND gross_total > 0");
            t.HasCheckConstraint("ck_trade_notes_used", "credit_used >= 0 AND credit_used <= gross_total");
            t.HasCheckConstraint("ck_trade_notes_side",
                "(side = 'Receivable' AND customer_id IS NOT NULL AND supplier_id IS NULL AND ap_bill_id IS NULL) OR (side = 'Payable' AND supplier_id IS NOT NULL AND customer_id IS NULL AND ar_invoice_id IS NULL)");
        });
        b.HasKey(x => x.Id);
        b.Ignore(x => x.Side);
        b.HasDiscriminator<string>("side").HasValue<ArCreditNote>("Receivable").HasValue<ApDebitNote>("Payable");
        b.Property<string>("side").HasMaxLength(10);
        b.Property(x => x.Number).HasMaxLength(20).IsRequired();
        b.Property(x => x.PartyCode).HasMaxLength(Customer.CodeMaxLength).IsRequired();
        b.Property(x => x.DocumentNumber).HasMaxLength(20);
        b.Property(x => x.PartyNumber).HasMaxLength(50);
        b.Property(x => x.SourceModule).HasMaxLength(20);
        b.Property(x => x.Reference).HasMaxLength(50);
        b.HasIndex(x => new { x.SourceModule, x.Reference }).IsUnique().HasFilter("source_module IS NOT NULL");
        b.Property(x => x.CurrencyCode).HasMaxLength(3).IsRequired();
        b.Property(x => x.Description).HasMaxLength(200).IsRequired();
        b.Property(x => x.NetTotal).HasPrecision(19, 4);
        b.Property(x => x.TaxTotal).HasPrecision(19, 4);
        b.Property(x => x.GrossTotal).HasPrecision(19, 4);
        b.Property(x => x.CreditUsed).HasPrecision(19, 4);
        b.Property(x => x.ExchangeRate).HasPrecision(18, Domain.ExchangeRate.RateDecimals);
        b.Ignore(x => x.PartyId);
        b.Ignore(x => x.DocumentId);
        b.Ignore(x => x.IsPosted);
        b.Ignore(x => x.Kind);
        b.Ignore(x => x.Amount);
        b.Ignore(x => x.Available);
        b.HasIndex(x => x.Number).IsUnique();
        b.HasIndex(x => x.PartyCode);
        b.HasOne<Customer>().WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Supplier>().WithMany().HasForeignKey(x => x.SupplierId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ArInvoice>().WithMany().HasForeignKey(x => x.ArInvoiceId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ApBill>().WithMany().HasForeignKey(x => x.ApBillId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.Lines).WithOne().HasForeignKey(l => l.TradeNoteId).OnDelete(DeleteBehavior.Cascade);
        b.Navigation(x => x.Lines).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class TradeNoteLineConfiguration : IEntityTypeConfiguration<TradeNoteLine>
{
    public void Configure(EntityTypeBuilder<TradeNoteLine> b)
    {
        b.ToTable("trade_note_lines", t => t.HasCheckConstraint("ck_trade_note_lines_amounts", "quantity > 0 AND unit_price >= 0 AND net >= 0 AND tax >= 0 AND base_net >= 0"));
        b.Property(x => x.Id).ValueGeneratedNever(); // ids made in code: lines added to a saved parent are inserts
        b.HasKey(x => x.Id);
        b.Property(x => x.Description).HasMaxLength(200).IsRequired();
        b.Property(x => x.AccountCode).HasMaxLength(20).IsRequired();
        b.Property(x => x.Quantity).HasPrecision(19, 4);
        b.Property(x => x.UnitPrice).HasPrecision(19, 4);
        b.Property(x => x.TaxCode).HasMaxLength(TaxCode.CodeMaxLength);
        b.Property(x => x.Net).HasPrecision(19, 4);
        b.Property(x => x.Tax).HasPrecision(19, 4);
        b.Property(x => x.BaseNet).HasPrecision(19, 4);
        b.HasIndex(x => new { x.TradeNoteId, x.LineNo }).IsUnique();
    }
}

internal sealed class TradeRefundConfiguration : IEntityTypeConfiguration<TradeRefund>
{
    public void Configure(EntityTypeBuilder<TradeRefund> b)
    {
        b.ToTable("trade_refunds", t =>
        {
            t.HasCheckConstraint("ck_trade_refunds_amount", "amount > 0");
            t.HasCheckConstraint("ck_trade_refunds_source", "num_nonnulls(ar_receipt_id, ap_payment_id, trade_note_id) = 1");
        });
        b.HasKey(x => x.Id);
        b.Ignore(x => x.Side);
        b.HasDiscriminator<string>("side").HasValue<ArRefund>("Receivable").HasValue<ApRefund>("Payable");
        b.Property<string>("side").HasMaxLength(10);
        b.Property(x => x.Number).HasMaxLength(20).IsRequired();
        b.Property(x => x.PartyCode).HasMaxLength(Customer.CodeMaxLength).IsRequired();
        b.Property(x => x.CurrencyCode).HasMaxLength(3).IsRequired();
        b.Property(x => x.Amount).HasPrecision(19, 4);
        b.Property(x => x.BankAccountCode).HasMaxLength(20).IsRequired();
        b.Property(x => x.Reference).HasMaxLength(50);
        b.Property(x => x.SourceNumber).HasMaxLength(20).IsRequired();
        b.Property(x => x.ExchangeRate).HasPrecision(18, Domain.ExchangeRate.RateDecimals);
        b.Ignore(x => x.SourceKind);
        b.Ignore(x => x.SourceId);
        b.Ignore(x => x.IsPosted);
        b.HasIndex(x => x.Number).IsUnique();
        b.HasIndex(x => x.PartyCode);
        b.HasOne<ArReceipt>().WithMany().HasForeignKey(x => x.ArReceiptId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ApPayment>().WithMany().HasForeignKey(x => x.ApPaymentId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<TradeNote>().WithMany().HasForeignKey(x => x.TradeNoteId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class CreditUseConfiguration : IEntityTypeConfiguration<CreditUse>
{
    public void Configure(EntityTypeBuilder<CreditUse> b)
    {
        b.ToTable("credit_uses", t =>
        {
            t.HasCheckConstraint("ck_credit_uses_amount", "amount > 0");
            t.HasCheckConstraint("ck_credit_uses_source", "num_nonnulls(ar_receipt_id, ap_payment_id, trade_note_id) = 1");
            t.HasCheckConstraint("ck_credit_uses_target", "num_nonnulls(ar_invoice_id, ap_bill_id, trade_refund_id) = 1");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Side).HasConversion<string>().HasMaxLength(10);
        b.Property(x => x.PartyCode).HasMaxLength(Customer.CodeMaxLength).IsRequired();
        b.Property(x => x.CurrencyCode).HasMaxLength(3).IsRequired();
        b.Property(x => x.Amount).HasPrecision(19, 4);
        b.Property(x => x.SourceNumber).HasMaxLength(20).IsRequired();
        b.Property(x => x.TargetNumber).HasMaxLength(20).IsRequired();
        b.Ignore(x => x.SourceKind);
        b.Ignore(x => x.SourceId);
        b.Ignore(x => x.DocumentId);
        b.HasIndex(x => x.PartyCode);
        b.HasOne<ArReceipt>().WithMany().HasForeignKey(x => x.ArReceiptId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ApPayment>().WithMany().HasForeignKey(x => x.ApPaymentId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<TradeNote>().WithMany().HasForeignKey(x => x.TradeNoteId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ArInvoice>().WithMany().HasForeignKey(x => x.ArInvoiceId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ApBill>().WithMany().HasForeignKey(x => x.ApBillId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<TradeRefund>().WithMany().HasForeignKey(x => x.TradeRefundId).OnDelete(DeleteBehavior.Restrict);
    }
}
