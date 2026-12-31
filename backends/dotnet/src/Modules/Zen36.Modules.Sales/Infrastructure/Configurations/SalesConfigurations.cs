using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Zen36.Modules.Sales.Domain;

namespace Zen36.Modules.Sales.Infrastructure.Configurations;

// Freeze and no-delete triggers are hand-written SQL (db/postgres/migrations/sales/002_proc_guards.sql).
internal sealed class SalesOrderConfiguration : IEntityTypeConfiguration<SalesOrder>
{
    public void Configure(EntityTypeBuilder<SalesOrder> b)
    {
        b.ToTable("sales_orders", t => t.HasCheckConstraint("ck_sales_orders_dates", "expected_date IS NULL OR expected_date >= order_date"));
        b.HasKey(x => x.Id);
        b.Property(x => x.Number).HasMaxLength(20).IsRequired();
        b.Property(x => x.CustomerCode).HasMaxLength(20).IsRequired();
        b.Property(x => x.CustomerName).HasMaxLength(200).IsRequired();
        b.Property(x => x.CurrencyCode).HasMaxLength(3).IsRequired();
        b.Property(x => x.WarehouseCode).HasMaxLength(30);
        b.Property(x => x.Reference).HasMaxLength(50);
        b.Property(x => x.Notes).HasMaxLength(500);
        b.Property(x => x.State).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.QuoteNumber).HasMaxLength(20);
        b.Property(x => x.NetTotal).HasPrecision(19, 4);
        b.Property(x => x.CreditException).HasMaxLength(300);
        b.Ignore(x => x.IsOpen);
        b.HasIndex(x => x.Number).IsUnique();
        b.HasIndex(x => new { x.CustomerCode, x.OrderDate });
        b.HasMany(x => x.Lines).WithOne().HasForeignKey(l => l.OrderId).OnDelete(DeleteBehavior.Cascade);
        b.Navigation(x => x.Lines).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class SalesOrderLineConfiguration : IEntityTypeConfiguration<SalesOrderLine>
{
    public void Configure(EntityTypeBuilder<SalesOrderLine> b)
    {
        b.ToTable("sales_order_lines", t =>
        {
            t.HasCheckConstraint("ck_sales_order_lines_quantities", "quantity > 0 AND unit_price >= 0 AND delivered >= 0 AND delivered <= quantity AND invoiced >= 0 AND returned >= 0 AND invoiced + returned <= delivered");
        b.Property(x => x.Id).ValueGeneratedNever(); // ids made in code: lines added to a saved parent are inserts
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.ItemCode).HasMaxLength(30);
        b.Property(x => x.IncomeAccountCode).HasMaxLength(20).IsRequired();
        b.Property(x => x.Description).HasMaxLength(200).IsRequired();
        b.Property(x => x.Quantity).HasPrecision(19, 4);
        b.Property(x => x.UnitPrice).HasPrecision(19, 6);
        b.Property(x => x.TaxCode).HasMaxLength(20);
        b.Property(x => x.OfferCode).HasMaxLength(20);
        b.Property(x => x.OfferName).HasMaxLength(60);
        b.Property(x => x.Net).HasPrecision(19, 4);
        b.Property(x => x.BasePrice).HasPrecision(19, 6);
        b.Property(x => x.DiscountPercent).HasPrecision(5, 2);
        b.Property(x => x.AgreedPrice).HasPrecision(19, 6);
        b.Property(x => x.Delivered).HasPrecision(19, 4);
        b.Property(x => x.Invoiced).HasPrecision(19, 4);
        b.Property(x => x.Returned).HasPrecision(19, 4).HasDefaultValue(0m);
        b.Ignore(x => x.IsDone);
        b.Ignore(x => x.IsStock);
        b.Ignore(x => x.ToDeliver);
        b.Ignore(x => x.ToInvoice);
        b.HasIndex(x => new { x.OrderId, x.LineNo }).IsUnique();
    }
}

internal sealed class DeliveryConfiguration : IEntityTypeConfiguration<Delivery>
{
    public void Configure(EntityTypeBuilder<Delivery> b)
    {
        b.ToTable("deliveries");
        b.HasKey(x => x.Id);
        b.Property(x => x.Number).HasMaxLength(20).IsRequired();
        b.Property(x => x.OrderNumber).HasMaxLength(20).IsRequired();
        b.Property(x => x.WarehouseCode).HasMaxLength(30);
        b.Property(x => x.Notes).HasMaxLength(500);
        b.Property(x => x.StockDocumentNumber).HasMaxLength(20);
        b.Property(x => x.PostingError).HasMaxLength(Delivery.PostingErrorMaxLength);
        b.Ignore(x => x.IsPosted);
        b.Ignore(x => x.ReadyToPost);
        b.Ignore(x => x.IsOpen);
        b.Ignore(x => x.HasStock);
        b.Ignore(x => x.SourceKey);
        b.HasIndex(x => x.Number).IsUnique();
        b.HasIndex(x => x.OrderId);
        b.HasOne<SalesOrder>().WithMany().HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.Lines).WithOne().HasForeignKey(l => l.DeliveryId).OnDelete(DeleteBehavior.Cascade);
        b.Navigation(x => x.Lines).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class DeliveryLineConfiguration : IEntityTypeConfiguration<DeliveryLine>
{
    public void Configure(EntityTypeBuilder<DeliveryLine> b)
    {
        b.ToTable("delivery_lines", t => t.HasCheckConstraint("ck_delivery_lines_quantity", "quantity > 0"));
        b.Property(x => x.Id).ValueGeneratedNever(); // ids made in code: lines added to a saved parent are inserts
        b.HasKey(x => x.Id);
        b.Property(x => x.ItemCode).HasMaxLength(30);
        b.Property(x => x.Description).HasMaxLength(200).IsRequired();
        b.Property(x => x.Quantity).HasPrecision(19, 4);
        b.Property(x => x.UnitPrice).HasPrecision(19, 6);
        b.HasIndex(x => new { x.DeliveryId, x.OrderLineNo }).IsUnique();
    }
}

internal sealed class SalesInvoiceConfiguration : IEntityTypeConfiguration<SalesInvoice>
{
    public void Configure(EntityTypeBuilder<SalesInvoice> b)
    {
        b.ToTable("sales_invoices");
        b.HasKey(x => x.Id);
        b.Property(x => x.Number).HasMaxLength(20).IsRequired();
        b.Property(x => x.OrderNumber).HasMaxLength(20).IsRequired();
        b.Property(x => x.CustomerCode).HasMaxLength(20).IsRequired();
        b.Property(x => x.ArInvoiceNumber).HasMaxLength(20).IsRequired();
        b.Property(x => x.GrossTotal).HasPrecision(19, 4);
        b.HasIndex(x => x.Number).IsUnique();
        b.HasIndex(x => new { x.CustomerCode, x.InvoiceDate });
        b.HasIndex(x => x.ArInvoiceId).IsUnique();
        b.HasIndex(x => x.OrderId);
        b.HasOne<SalesOrder>().WithMany().HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.Lines).WithOne().HasForeignKey(l => l.InvoiceId).OnDelete(DeleteBehavior.Cascade);
        b.Navigation(x => x.Lines).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class SalesInvoiceLineConfiguration : IEntityTypeConfiguration<SalesInvoiceLine>
{
    public void Configure(EntityTypeBuilder<SalesInvoiceLine> b)
    {
        b.ToTable("sales_invoice_lines", t => t.HasCheckConstraint("ck_sales_invoice_lines_amounts", "quantity > 0 AND unit_price >= 0"));
        b.Property(x => x.Id).ValueGeneratedNever(); // ids made in code: lines added to a saved parent are inserts
        b.HasKey(x => x.Id);
        b.Property(x => x.Quantity).HasPrecision(19, 4);
        b.Property(x => x.UnitPrice).HasPrecision(19, 6);
        b.HasIndex(x => new { x.InvoiceId, x.OrderLineNo }).IsUnique();
    }
}

internal sealed class SalesReturnConfiguration : IEntityTypeConfiguration<SalesReturn>
{
    public void Configure(EntityTypeBuilder<SalesReturn> b)
    {
        b.ToTable("sales_returns");
        b.HasKey(x => x.Id);
        b.Property(x => x.Number).HasMaxLength(20).IsRequired();
        b.Property(x => x.OrderNumber).HasMaxLength(20).IsRequired();
        b.Property(x => x.CustomerCode).HasMaxLength(20).IsRequired();
        b.Property(x => x.DeliveryNumber).HasMaxLength(20).IsRequired();
        b.Property(x => x.InvoiceNumber).HasMaxLength(20);
        b.Property(x => x.Reason).HasMaxLength(200).IsRequired();
        b.Property(x => x.CreditNoteNumber).HasMaxLength(20);
        b.Property(x => x.StockDocumentNumber).HasMaxLength(20);
        b.Property(x => x.PostingError).HasMaxLength(SalesReturn.PostingErrorMaxLength);
        b.Ignore(x => x.IsPosted);
        b.Ignore(x => x.ReadyToPost);
        b.Ignore(x => x.SourceKey);
        b.HasIndex(x => x.Number).IsUnique();
        b.HasIndex(x => x.OrderId);
        b.HasOne<SalesOrder>().WithMany().HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Delivery>().WithMany().HasForeignKey(x => x.DeliveryId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<SalesInvoice>().WithMany().HasForeignKey(x => x.InvoiceId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.Lines).WithOne().HasForeignKey(l => l.ReturnId).OnDelete(DeleteBehavior.Cascade);
        b.Navigation(x => x.Lines).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class SalesReturnLineConfiguration : IEntityTypeConfiguration<SalesReturnLine>
{
    public void Configure(EntityTypeBuilder<SalesReturnLine> b)
    {
        b.ToTable("sales_return_lines", t => t.HasCheckConstraint("ck_sales_return_lines_quantity", "quantity > 0"));
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever(); // ids made in code: lines added to a saved parent are inserts
        b.Property(x => x.ItemCode).HasMaxLength(30);
        b.Property(x => x.Description).HasMaxLength(200).IsRequired();
        b.Property(x => x.Quantity).HasPrecision(19, 4);
        b.Property(x => x.UnitPrice).HasPrecision(19, 6);
        b.HasIndex(x => new { x.ReturnId, x.OrderLineNo }).IsUnique();
    }
}

internal sealed class SalesDocumentCounterConfiguration : IEntityTypeConfiguration<SalesDocumentCounter>
{
    public void Configure(EntityTypeBuilder<SalesDocumentCounter> b)
    {
        b.ToTable("document_counters");
        b.HasKey(x => x.Series);
        b.Property(x => x.Series).HasMaxLength(30);
    }
}
