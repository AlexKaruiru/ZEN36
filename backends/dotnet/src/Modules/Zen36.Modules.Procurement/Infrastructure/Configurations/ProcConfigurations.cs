using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Zen36.Modules.Procurement.Domain;

namespace Zen36.Modules.Procurement.Infrastructure.Configurations;

// Freeze and no-delete triggers are hand-written SQL (db/postgres/migrations/proc/002_proc_guards.sql).
internal sealed class PurchaseOrderConfiguration : IEntityTypeConfiguration<PurchaseOrder>
{
    public void Configure(EntityTypeBuilder<PurchaseOrder> b)
    {
        b.ToTable("purchase_orders", t => t.HasCheckConstraint("ck_purchase_orders_dates", "expected_date IS NULL OR expected_date >= order_date"));
        b.HasKey(x => x.Id);
        b.Property(x => x.Number).HasMaxLength(20).IsRequired();
        b.Property(x => x.SupplierCode).HasMaxLength(20).IsRequired();
        b.Property(x => x.SupplierName).HasMaxLength(200).IsRequired();
        b.Property(x => x.CurrencyCode).HasMaxLength(3).IsRequired();
        b.Property(x => x.WarehouseCode).HasMaxLength(30);
        b.Property(x => x.Reference).HasMaxLength(50);
        b.Property(x => x.Notes).HasMaxLength(500);
        b.Property(x => x.State).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.NetTotal).HasPrecision(19, 4);
        b.Ignore(x => x.IsOpen);
        b.HasIndex(x => x.Number).IsUnique();
        b.HasIndex(x => new { x.SupplierCode, x.OrderDate });
        b.HasMany(x => x.Lines).WithOne().HasForeignKey(l => l.OrderId).OnDelete(DeleteBehavior.Cascade);
        b.Navigation(x => x.Lines).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class PurchaseOrderLineConfiguration : IEntityTypeConfiguration<PurchaseOrderLine>
{
    public void Configure(EntityTypeBuilder<PurchaseOrderLine> b)
    {
        b.ToTable("purchase_order_lines", t =>
        {
            t.HasCheckConstraint("ck_purchase_order_lines_kind", "(item_code IS NULL) <> (expense_account_code IS NULL)");
        b.Property(x => x.Id).ValueGeneratedNever(); // ids made in code: lines added to a saved parent are inserts
            t.HasCheckConstraint("ck_purchase_order_lines_quantities", "quantity > 0 AND unit_price >= 0 AND received >= 0 AND received <= quantity AND invoiced >= 0 AND returned >= 0 AND invoiced + returned <= received AND unbilled_value >= 0");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.ItemCode).HasMaxLength(30);
        b.Property(x => x.ExpenseAccountCode).HasMaxLength(20);
        b.Property(x => x.Description).HasMaxLength(200).IsRequired();
        b.Property(x => x.Quantity).HasPrecision(19, 4);
        b.Property(x => x.UnitPrice).HasPrecision(19, 6);
        b.Property(x => x.TaxCode).HasMaxLength(20);
        b.Property(x => x.Net).HasPrecision(19, 4);
        b.Property(x => x.Received).HasPrecision(19, 4);
        b.Property(x => x.Invoiced).HasPrecision(19, 4);
        b.Property(x => x.Returned).HasPrecision(19, 4);
        b.Property(x => x.UnbilledValue).HasPrecision(19, 4).HasDefaultValue(0m);
        b.Ignore(x => x.IsDone);
        b.Ignore(x => x.IsStock);
        b.Ignore(x => x.ToReceive);
        b.Ignore(x => x.ToInvoice);
        b.HasIndex(x => new { x.OrderId, x.LineNo }).IsUnique();
    }
}

internal sealed class GoodsReceiptConfiguration : IEntityTypeConfiguration<GoodsReceipt>
{
    public void Configure(EntityTypeBuilder<GoodsReceipt> b)
    {
        b.ToTable("goods_receipts");
        b.HasKey(x => x.Id);
        b.Property(x => x.Number).HasMaxLength(20).IsRequired();
        b.Property(x => x.OrderNumber).HasMaxLength(20).IsRequired();
        b.Property(x => x.WarehouseCode).HasMaxLength(30);
        b.Property(x => x.Notes).HasMaxLength(500);
        b.Property(x => x.StockDocumentNumber).HasMaxLength(20);
        b.Property(x => x.PostingError).HasMaxLength(GoodsReceipt.PostingErrorMaxLength);
        b.Property(x => x.ExchangeRate).HasPrecision(18, 8);
        b.Property(x => x.ShipmentNumber).HasMaxLength(20);
        b.HasOne<Shipment>().WithMany().HasForeignKey(x => x.ShipmentId).OnDelete(DeleteBehavior.Restrict);
        b.Ignore(x => x.IsPosted);
        b.Ignore(x => x.ReadyToPost);
        b.Ignore(x => x.IsOpen);
        b.Ignore(x => x.HasStock);
        b.Ignore(x => x.SourceKey);
        b.HasIndex(x => x.Number).IsUnique();
        b.HasIndex(x => x.OrderId);
        b.HasOne<PurchaseOrder>().WithMany().HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.Lines).WithOne().HasForeignKey(l => l.ReceiptId).OnDelete(DeleteBehavior.Cascade);
        b.Navigation(x => x.Lines).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class GoodsReceiptLineConfiguration : IEntityTypeConfiguration<GoodsReceiptLine>
{
    public void Configure(EntityTypeBuilder<GoodsReceiptLine> b)
    {
        b.ToTable("goods_receipt_lines", t => t.HasCheckConstraint("ck_goods_receipt_lines_quantity", "quantity > 0"));
        b.Property(x => x.Id).ValueGeneratedNever(); // ids made in code: lines added to a saved parent are inserts
        b.HasKey(x => x.Id);
        b.Property(x => x.ItemCode).HasMaxLength(30);
        b.Property(x => x.Description).HasMaxLength(200).IsRequired();
        b.Property(x => x.Quantity).HasPrecision(19, 4);
        b.Property(x => x.UnitPrice).HasPrecision(19, 6);
        b.HasIndex(x => new { x.ReceiptId, x.OrderLineNo }).IsUnique();
        b.HasMany(x => x.Batches).WithOne().HasForeignKey(x => x.LineId).OnDelete(DeleteBehavior.Cascade);
        b.Navigation(x => x.Batches).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class GoodsReceiptBatchConfiguration : IEntityTypeConfiguration<GoodsReceiptBatch>
{
    public void Configure(EntityTypeBuilder<GoodsReceiptBatch> b)
    {
        b.ToTable("goods_receipt_batches", t => t.HasCheckConstraint("ck_goods_receipt_batches_quantity", "quantity > 0"));
        b.Property(x => x.Id).ValueGeneratedNever();
        b.HasKey(x => x.Id);
        b.Property(x => x.Code).HasMaxLength(50).IsRequired();
        b.Property(x => x.Quantity).HasPrecision(19, 4);
        b.HasIndex(x => new { x.LineId, x.Code }).IsUnique();
    }
}

internal sealed class SupplierInvoiceConfiguration : IEntityTypeConfiguration<SupplierInvoice>
{
    public void Configure(EntityTypeBuilder<SupplierInvoice> b)
    {
        b.ToTable("supplier_invoices");
        b.HasKey(x => x.Id);
        b.Property(x => x.Number).HasMaxLength(20).IsRequired();
        b.Property(x => x.OrderNumber).HasMaxLength(20).IsRequired();
        b.Property(x => x.SupplierCode).HasMaxLength(20).IsRequired();
        b.Property(x => x.SupplierInvoiceNumber).HasMaxLength(50).IsRequired();
        b.Property(x => x.BillNumber).HasMaxLength(20).IsRequired();
        b.Property(x => x.GrossTotal).HasPrecision(19, 4);
        b.HasIndex(x => x.Number).IsUnique();
        b.HasIndex(x => new { x.SupplierCode, x.SupplierInvoiceNumber }).IsUnique();
        b.HasIndex(x => x.BillId).IsUnique();
        b.HasIndex(x => x.OrderId);
        b.HasOne<PurchaseOrder>().WithMany().HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.Lines).WithOne().HasForeignKey(l => l.InvoiceId).OnDelete(DeleteBehavior.Cascade);
        b.Navigation(x => x.Lines).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class SupplierInvoiceLineConfiguration : IEntityTypeConfiguration<SupplierInvoiceLine>
{
    public void Configure(EntityTypeBuilder<SupplierInvoiceLine> b)
    {
        b.ToTable("supplier_invoice_lines", t => t.HasCheckConstraint("ck_supplier_invoice_lines_amounts", "quantity > 0 AND unit_price >= 0"));
        b.Property(x => x.Id).ValueGeneratedNever(); // ids made in code: lines added to a saved parent are inserts
        b.HasKey(x => x.Id);
        b.Property(x => x.Quantity).HasPrecision(19, 4);
        b.Property(x => x.UnitPrice).HasPrecision(19, 6);
        b.HasIndex(x => new { x.InvoiceId, x.OrderLineNo }).IsUnique();
    }
}

internal sealed class PurchaseReturnConfiguration : IEntityTypeConfiguration<PurchaseReturn>
{
    public void Configure(EntityTypeBuilder<PurchaseReturn> b)
    {
        b.ToTable("purchase_returns");
        b.HasKey(x => x.Id);
        b.Property(x => x.Number).HasMaxLength(20).IsRequired();
        b.Property(x => x.OrderNumber).HasMaxLength(20).IsRequired();
        b.Property(x => x.SupplierCode).HasMaxLength(20).IsRequired();
        b.Property(x => x.ReceiptNumber).HasMaxLength(20).IsRequired();
        b.Property(x => x.InvoiceNumber).HasMaxLength(20);
        b.Property(x => x.Reason).HasMaxLength(200).IsRequired();
        b.Property(x => x.DebitNoteNumber).HasMaxLength(20);
        b.Property(x => x.StockDocumentNumber).HasMaxLength(20);
        b.Property(x => x.PostingError).HasMaxLength(PurchaseReturn.PostingErrorMaxLength);
        b.Ignore(x => x.IsPosted);
        b.Ignore(x => x.ReadyToPost);
        b.Ignore(x => x.SourceKey);
        b.HasIndex(x => x.Number).IsUnique();
        b.HasIndex(x => x.OrderId);
        b.HasOne<PurchaseOrder>().WithMany().HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<GoodsReceipt>().WithMany().HasForeignKey(x => x.ReceiptId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<SupplierInvoice>().WithMany().HasForeignKey(x => x.InvoiceId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.Lines).WithOne().HasForeignKey(l => l.ReturnId).OnDelete(DeleteBehavior.Cascade);
        b.Navigation(x => x.Lines).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class PurchaseReturnLineConfiguration : IEntityTypeConfiguration<PurchaseReturnLine>
{
    public void Configure(EntityTypeBuilder<PurchaseReturnLine> b)
    {
        b.ToTable("purchase_return_lines", t => t.HasCheckConstraint("ck_purchase_return_lines_quantity", "quantity > 0"));
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever(); // ids made in code: lines added to a saved parent are inserts
        b.Property(x => x.ItemCode).HasMaxLength(30);
        b.Property(x => x.Description).HasMaxLength(200).IsRequired();
        b.Property(x => x.Quantity).HasPrecision(19, 4);
        b.Property(x => x.UnitPrice).HasPrecision(19, 6);
        b.HasIndex(x => new { x.ReturnId, x.OrderLineNo }).IsUnique();
    }
}

internal sealed class LandedCostConfiguration : IEntityTypeConfiguration<LandedCost>
{
    public void Configure(EntityTypeBuilder<LandedCost> b)
    {
        b.ToTable("landed_costs", t => t.HasCheckConstraint("ck_landed_costs_amounts", "total > 0 AND (posted_at IS NULL OR (in_stock >= 0 AND in_stock <= total))"));
        b.HasKey(x => x.Id);
        b.Property(x => x.Number).HasMaxLength(20).IsRequired();
        b.Property(x => x.Reference).HasMaxLength(50);
        b.Property(x => x.Notes).HasMaxLength(500);
        b.Property(x => x.WarehouseCode).HasMaxLength(30).IsRequired();
        b.Property(x => x.Total).HasPrecision(19, 4);
        b.Property(x => x.InStock).HasPrecision(19, 4);
        b.Property(x => x.StockDocumentNumber).HasMaxLength(20);
        b.Property(x => x.PostingError).HasMaxLength(LandedCost.PostingErrorMaxLength);
        b.Ignore(x => x.IsPosted);
        b.Ignore(x => x.ReadyToPost);
        b.Ignore(x => x.SourceKey);
        b.HasIndex(x => x.Number).IsUnique();
        b.HasMany(x => x.Receipts).WithOne().HasForeignKey(l => l.LandedCostId).OnDelete(DeleteBehavior.Cascade);
        b.HasMany(x => x.Costs).WithOne().HasForeignKey(l => l.LandedCostId).OnDelete(DeleteBehavior.Cascade);
        b.HasMany(x => x.Items).WithOne().HasForeignKey(l => l.LandedCostId).OnDelete(DeleteBehavior.Cascade);
        b.Navigation(x => x.Receipts).UsePropertyAccessMode(PropertyAccessMode.Field);
        b.Navigation(x => x.Costs).UsePropertyAccessMode(PropertyAccessMode.Field);
        b.Navigation(x => x.Items).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class LandedCostReceiptConfiguration : IEntityTypeConfiguration<LandedCostReceipt>
{
    public void Configure(EntityTypeBuilder<LandedCostReceipt> b)
    {
        b.ToTable("landed_cost_receipts");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.ReceiptNumber).HasMaxLength(20).IsRequired();
        b.Property(x => x.OrderNumber).HasMaxLength(20).IsRequired();
        b.HasIndex(x => new { x.LandedCostId, x.ReceiptId }).IsUnique();
        b.HasOne<GoodsReceipt>().WithMany().HasForeignKey(x => x.ReceiptId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class LandedCostLineConfiguration : IEntityTypeConfiguration<LandedCostLine>
{
    public void Configure(EntityTypeBuilder<LandedCostLine> b)
    {
        b.ToTable("landed_cost_lines", t => t.HasCheckConstraint("ck_landed_cost_lines_amount", "amount > 0"));
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Description).HasMaxLength(200).IsRequired();
        b.Property(x => x.Amount).HasPrecision(19, 4);
        b.Property(x => x.Basis).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.ItemCode).HasMaxLength(30);
        b.HasIndex(x => new { x.LandedCostId, x.LineNo }).IsUnique();
    }
}

internal sealed class LandedCostItemConfiguration : IEntityTypeConfiguration<LandedCostItem>
{
    public void Configure(EntityTypeBuilder<LandedCostItem> b)
    {
        b.ToTable("landed_cost_items", t => t.HasCheckConstraint("ck_landed_cost_items_amounts", "quantity > 0 AND value >= 0 AND share >= 0"));
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.ItemCode).HasMaxLength(30).IsRequired();
        b.Property(x => x.Description).HasMaxLength(200).IsRequired();
        b.Property(x => x.Quantity).HasPrecision(19, 4);
        b.Property(x => x.Value).HasPrecision(19, 4);
        b.Property(x => x.UnitWeight).HasPrecision(19, 6);
        b.Property(x => x.Share).HasPrecision(19, 4);
        b.HasIndex(x => new { x.LandedCostId, x.ItemCode }).IsUnique();
    }
}

internal sealed class ShipmentConfiguration : IEntityTypeConfiguration<Shipment>
{
    public void Configure(EntityTypeBuilder<Shipment> b)
    {
        b.ToTable("shipments");
        b.HasKey(x => x.Id);
        b.Property(x => x.Number).HasMaxLength(20).IsRequired();
        b.Property(x => x.Mode).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Carrier).HasMaxLength(100);
        b.Property(x => x.TransportNumber).HasMaxLength(50);
        b.Property(x => x.Containers).HasMaxLength(200);
        b.Property(x => x.Port).HasMaxLength(100);
        b.Property(x => x.Agent).HasMaxLength(100);
        b.Property(x => x.DeclarationNumber).HasMaxLength(50);
        b.Property(x => x.EntryNumber).HasMaxLength(50);
        b.Property(x => x.Notes).HasMaxLength(500);
        b.Property(x => x.ClosedBy).HasMaxLength(100);
        b.Ignore(x => x.IsClosed);
        b.Ignore(x => x.State);
        b.HasIndex(x => x.Number).IsUnique();
        b.HasMany(x => x.Orders).WithOne().HasForeignKey(l => l.ShipmentId).OnDelete(DeleteBehavior.Cascade);
        b.HasMany(x => x.Papers).WithOne().HasForeignKey(l => l.ShipmentId).OnDelete(DeleteBehavior.Cascade);
        b.HasMany(x => x.Costs).WithOne().HasForeignKey(l => l.ShipmentId).OnDelete(DeleteBehavior.Cascade);
        b.Navigation(x => x.Orders).UsePropertyAccessMode(PropertyAccessMode.Field);
        b.Navigation(x => x.Papers).UsePropertyAccessMode(PropertyAccessMode.Field);
        b.Navigation(x => x.Costs).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class ShipmentOrderConfiguration : IEntityTypeConfiguration<ShipmentOrder>
{
    public void Configure(EntityTypeBuilder<ShipmentOrder> b)
    {
        b.ToTable("shipment_orders");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.OrderNumber).HasMaxLength(20).IsRequired();
        b.Property(x => x.SupplierName).HasMaxLength(200).IsRequired();
        b.HasIndex(x => new { x.ShipmentId, x.OrderId }).IsUnique();
        b.HasOne<PurchaseOrder>().WithMany().HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ShipmentPaperConfiguration : IEntityTypeConfiguration<ShipmentPaper>
{
    public void Configure(EntityTypeBuilder<ShipmentPaper> b)
    {
        b.ToTable("shipment_papers");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Kind).HasMaxLength(100).IsRequired();
        b.Property(x => x.Number).HasMaxLength(50);
        b.HasIndex(x => new { x.ShipmentId, x.LineNo }).IsUnique();
    }
}

internal sealed class ShipmentCostConfiguration : IEntityTypeConfiguration<ShipmentCost>
{
    public void Configure(EntityTypeBuilder<ShipmentCost> b)
    {
        b.ToTable("shipment_costs", t => t.HasCheckConstraint("ck_shipment_costs_amount", "amount > 0"));
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Description).HasMaxLength(200).IsRequired();
        b.Property(x => x.Amount).HasPrecision(19, 4);
        b.Property(x => x.Basis).HasConversion<string>().HasMaxLength(20);
        b.HasIndex(x => new { x.ShipmentId, x.LineNo }).IsUnique();
    }
}

internal sealed class ProcDocumentCounterConfiguration : IEntityTypeConfiguration<ProcDocumentCounter>
{
    public void Configure(EntityTypeBuilder<ProcDocumentCounter> b)
    {
        b.ToTable("document_counters");
        b.HasKey(x => x.Series);
        b.Property(x => x.Series).HasMaxLength(30);
    }
}
