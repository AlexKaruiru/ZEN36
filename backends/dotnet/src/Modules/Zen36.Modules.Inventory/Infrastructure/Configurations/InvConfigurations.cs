using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Zen36.Modules.Inventory.Domain;

namespace Zen36.Modules.Inventory.Infrastructure.Configurations;

// Freeze and no-delete triggers are hand-written SQL (db/postgres/migrations/inv/002_inv_guards.sql).
internal sealed class WarehouseConfiguration : IEntityTypeConfiguration<Warehouse>
{
    public void Configure(EntityTypeBuilder<Warehouse> b)
    {
        b.ToTable("warehouses");
        b.HasKey(x => x.Id);
        b.Property(x => x.Code).HasMaxLength(30).IsRequired();
        b.Property(x => x.Name).HasMaxLength(200).IsRequired();
        b.HasIndex(x => x.Code).IsUnique();
        b.HasIndex(x => x.IsTransit).IsUnique().HasFilter("is_transit");
    }
}

internal sealed class ItemConfiguration : IEntityTypeConfiguration<Item>
{
    public void Configure(EntityTypeBuilder<Item> b)
    {
        b.ToTable("items", t => 
        {
            t.HasCheckConstraint("ck_items_reorder_level", "reorder_level IS NULL OR reorder_level >= 0");
            t.HasCheckConstraint("ck_items_price", "price IS NULL OR price > 0");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Code).HasMaxLength(30).IsRequired();
        b.Property(x => x.Name).HasMaxLength(200).IsRequired();
        b.Property(x => x.Unit).HasMaxLength(20).IsRequired();
        b.Property(x => x.InventoryAccountCode).HasMaxLength(20).IsRequired();
        b.Property(x => x.AdjustmentAccountCode).HasMaxLength(20).IsRequired();
        b.Property(x => x.ReorderLevel).HasPrecision(19, 4);
        b.Property(x => x.Weight).HasPrecision(19, 6);
        b.HasIndex(x => x.Code).IsUnique();
        b.Property(x => x.GroupCode).HasMaxLength(30);
        b.Property(x => x.Price).HasPrecision(19, 4);
        b.Property(x => x.TaxCode).HasMaxLength(20);
        b.HasOne<ItemGroup>().WithMany().HasForeignKey(x => x.GroupCode).HasPrincipalKey(g => g.Code).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.Packs).WithOne().HasForeignKey(p => p.ItemId).OnDelete(DeleteBehavior.Cascade);
        b.Navigation(x => x.Packs).UsePropertyAccessMode(PropertyAccessMode.Field);
        b.HasMany(x => x.Barcodes).WithOne().HasForeignKey(p => p.ItemId).OnDelete(DeleteBehavior.Cascade);
        b.Navigation(x => x.Barcodes).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class ItemGroupConfiguration : IEntityTypeConfiguration<ItemGroup>
{
    public void Configure(EntityTypeBuilder<ItemGroup> b)
    {
        b.ToTable("item_groups");
        b.HasKey(x => x.Id);
        b.Property(x => x.Code).HasMaxLength(30).IsRequired();
        b.Property(x => x.Name).HasMaxLength(200).IsRequired();
    }
}

internal sealed class ItemPackConfiguration : IEntityTypeConfiguration<ItemPack>
{
    public void Configure(EntityTypeBuilder<ItemPack> b)
    {
        b.ToTable("item_packs", t => t.HasCheckConstraint("ck_item_packs_amounts", "quantity > 0 AND (price IS NULL OR price > 0)"));
        b.Property(x => x.Id).ValueGeneratedNever(); // ids made in code: packs added to a saved item are inserts
        b.HasKey(x => x.Id);
        b.Property(x => x.Name).HasMaxLength(20).IsRequired();
        b.Property(x => x.Quantity).HasPrecision(19, 4);
        b.Property(x => x.Price).HasPrecision(19, 4);
        b.HasIndex(x => new { x.ItemId, x.Name }).IsUnique();
    }
}

internal sealed class ItemBarcodeConfiguration : IEntityTypeConfiguration<ItemBarcode>
{
    public void Configure(EntityTypeBuilder<ItemBarcode> b)
    {
        b.ToTable("item_barcodes");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.HasKey(x => x.Id);
        b.Property(x => x.Code).HasMaxLength(50).IsRequired();
        b.Property(x => x.Pack).HasMaxLength(20);
        b.HasIndex(x => x.Code).IsUnique();
    }
}

internal sealed class OfferConfiguration : IEntityTypeConfiguration<Offer>
{
    public void Configure(EntityTypeBuilder<Offer> b)
    {
        b.ToTable("offers", t =>
        {
            t.HasCheckConstraint("ck_offers_value", "value > 0 AND (kind IN ('AmountOff', 'SetPrice') OR value <= 100)");
            t.HasCheckConstraint("ck_offers_quantities", "(kind = 'BuyGet') = (free_quantity IS NOT NULL) AND (kind IN ('PercentOff', 'AmountOff') OR quantity IS NOT NULL) AND (quantity IS NULL OR quantity > 0) AND (free_quantity IS NULL OR free_quantity > 0)");
            t.HasCheckConstraint("ck_offers_time", "last_day >= first_day AND days_mask BETWEEN 1 AND 127 AND (from_time IS NULL OR to_time IS NULL OR to_time > from_time)");
            t.HasCheckConstraint("ck_offers_stopped", "(stopped_at IS NULL) = (stopped_by IS NULL)");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Code).HasMaxLength(20).IsRequired();
        b.Property(x => x.Name).HasMaxLength(60).IsRequired();
        b.Property(x => x.Kind).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Value).HasPrecision(19, 4);
        b.Property(x => x.StoppedBy).HasMaxLength(100);
        b.Ignore(x => x.Days);
        b.Ignore(x => x.Items);
        b.Ignore(x => x.Groups);
        b.HasIndex(x => x.Code).IsUnique();
        b.HasIndex(x => x.LastDay);
        b.HasMany(x => x.Scopes).WithOne().HasForeignKey(s => s.OfferId).OnDelete(DeleteBehavior.Cascade);
        b.Navigation(x => x.Scopes).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class OfferScopeConfiguration : IEntityTypeConfiguration<OfferScope>
{
    public void Configure(EntityTypeBuilder<OfferScope> b)
    {
        b.ToTable("offer_scopes", t => t.HasCheckConstraint("ck_offer_scopes_one", "(item_code IS NULL) <> (group_code IS NULL)"));
        b.Property(x => x.Id).ValueGeneratedNever(); // ids made in code: rows added to a saved parent are inserts
        b.HasKey(x => x.Id);
        b.Property(x => x.ItemCode).HasMaxLength(30);
        b.Property(x => x.GroupCode).HasMaxLength(30);
        b.HasIndex(x => new { x.OfferId, x.ItemCode }).IsUnique().HasFilter("item_code IS NOT NULL");
        b.HasIndex(x => new { x.OfferId, x.GroupCode }).IsUnique().HasFilter("group_code IS NOT NULL");
        b.HasOne<Item>().WithMany().HasForeignKey(x => x.ItemCode).HasPrincipalKey(i => i.Code).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ItemGroup>().WithMany().HasForeignKey(x => x.GroupCode).HasPrincipalKey(g => g.Code).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class StockDocumentConfiguration : IEntityTypeConfiguration<StockDocument>
{
    public void Configure(EntityTypeBuilder<StockDocument> b)
    {
        b.ToTable("stock_documents", t =>
        {
            t.HasCheckConstraint("ck_stock_documents_transfer", "(kind = 'Transfer') = (to_warehouse_id IS NOT NULL) AND (to_warehouse_id IS NULL OR to_warehouse_id <> warehouse_id)");
            t.HasCheckConstraint("ck_stock_documents_contra", "(kind IN ('Receipt', 'Issue', 'CostChange')) = (contra_account_code IS NOT NULL)");
            t.HasCheckConstraint("ck_stock_documents_transit", "(transit_warehouse_id IS NULL OR kind IN ('Transfer', 'Arrival')) AND (kind <> 'Arrival' OR (transit_warehouse_id IS NOT NULL AND reverses_id IS NOT NULL))");
            t.HasCheckConstraint("ck_stock_documents_posted", "posted_at IS NULL OR total_value IS NOT NULL");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Number).HasMaxLength(20).IsRequired();
        b.Property(x => x.Kind).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.WarehouseCode).HasMaxLength(30).IsRequired();
        b.Property(x => x.ToWarehouseCode).HasMaxLength(30);
        b.Property(x => x.ContraAccountCode).HasMaxLength(20);
        b.Property(x => x.Reference).HasMaxLength(50);
        b.Property(x => x.Notes).HasMaxLength(500);
        b.Property(x => x.TotalValue).HasPrecision(19, 4);
        b.Property(x => x.PostingError).HasMaxLength(StockDocument.PostingErrorMaxLength);
        b.Ignore(x => x.IsPosted);
        b.Ignore(x => x.Travels);
        b.Ignore(x => x.ReadyToPost);
        b.Ignore(x => x.RecordType);
        b.Property(x => x.SourceKey).HasMaxLength(100);
        b.Property(x => x.SoldAccountCode).HasMaxLength(20);
        b.Property(x => x.Party).HasMaxLength(200);
        b.HasIndex(x => x.ReversesId).HasFilter("reverses_id IS NOT NULL");
        b.HasOne<StockDocument>().WithMany().HasForeignKey(x => x.ReversesId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => x.Number).IsUnique();
        b.HasIndex(x => x.SourceKey).IsUnique().HasFilter("source_key IS NOT NULL");
        b.HasIndex(x => new { x.Kind, x.Date });
        b.HasOne<Warehouse>().WithMany().HasForeignKey(x => x.WarehouseId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Warehouse>().WithMany().HasForeignKey(x => x.ToWarehouseId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => x.TransitWarehouseId).HasFilter("transit_warehouse_id IS NOT NULL");
        b.HasOne<Warehouse>().WithMany().HasForeignKey(x => x.TransitWarehouseId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.Lines).WithOne().HasForeignKey(l => l.DocumentId).OnDelete(DeleteBehavior.Cascade);
        b.Navigation(x => x.Lines).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class StockDocumentLineConfiguration : IEntityTypeConfiguration<StockDocumentLine>
{
    public void Configure(EntityTypeBuilder<StockDocumentLine> b)
    {
        b.ToTable("stock_document_lines", t => t.HasCheckConstraint(
            "ck_stock_document_lines_amounts", "quantity >= 0 AND (unit_cost IS NULL OR unit_cost >= 0) AND (value IS NULL OR value >= 0) AND (added_cost IS NULL OR added_cost >= 0) AND missing >= 0"));
        b.Property(x => x.Id).ValueGeneratedNever(); // ids made in code: lines added to a saved parent are inserts
        b.HasKey(x => x.Id);
        b.Property(x => x.ItemCode).HasMaxLength(30).IsRequired();
        b.Property(x => x.Quantity).HasPrecision(19, 4);
        b.Property(x => x.UnitCost).HasPrecision(19, 6);
        b.Property(x => x.AddedCost).HasPrecision(19, 4);
        b.Property(x => x.Missing).HasPrecision(19, 4);
        b.Property(x => x.QuantityChange).HasPrecision(19, 4);
        b.Property(x => x.Value).HasPrecision(19, 4);
        b.HasIndex(x => new { x.DocumentId, x.ItemId }).IsUnique();
        b.HasIndex(x => x.ItemId);
        b.HasOne<Item>().WithMany().HasForeignKey(x => x.ItemId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.Batches).WithOne().HasForeignKey(x => x.LineId).OnDelete(DeleteBehavior.Cascade);
        b.Navigation(x => x.Batches).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class StockDocumentLineBatchConfiguration : IEntityTypeConfiguration<StockDocumentLineBatch>
{
    public void Configure(EntityTypeBuilder<StockDocumentLineBatch> b)
    {
        b.ToTable("stock_document_line_batches", t => t.HasCheckConstraint("ck_stock_document_line_batches_quantity", "quantity >= 0 AND missing >= 0"));
        b.Property(x => x.Id).ValueGeneratedNever();
        b.HasKey(x => x.Id);
        b.Property(x => x.Code).HasMaxLength(StockBatch.CodeMaxLength).IsRequired();
        b.Property(x => x.Quantity).HasPrecision(19, 4);
        b.Property(x => x.Missing).HasPrecision(19, 4);
        b.HasIndex(x => new { x.LineId, x.Code }).IsUnique();
    }
}

internal sealed class StockBatchConfiguration : IEntityTypeConfiguration<StockBatch>
{
    public void Configure(EntityTypeBuilder<StockBatch> b)
    {
        b.ToTable("stock_batches");
        b.HasKey(x => x.Id);
        b.Property(x => x.Code).HasMaxLength(StockBatch.CodeMaxLength).IsRequired();
        b.HasIndex(x => new { x.ItemId, x.Code }).IsUnique();
        b.HasIndex(x => x.ExpiryDate);
        b.HasOne<Item>().WithMany().HasForeignKey(x => x.ItemId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class BatchBalanceConfiguration : IEntityTypeConfiguration<BatchBalance>
{
    public void Configure(EntityTypeBuilder<BatchBalance> b)
    {
        b.ToTable("batch_balances", t => t.HasCheckConstraint("ck_batch_balances_not_negative", "quantity >= 0"));
        b.HasKey(x => x.Id);
        b.Property(x => x.Quantity).HasPrecision(19, 4);
        b.HasIndex(x => new { x.BatchId, x.WarehouseId }).IsUnique();
        b.HasIndex(x => new { x.WarehouseId, x.ItemId });
        b.HasOne<StockBatch>().WithMany().HasForeignKey(x => x.BatchId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Item>().WithMany().HasForeignKey(x => x.ItemId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Warehouse>().WithMany().HasForeignKey(x => x.WarehouseId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class BatchMoveConfiguration : IEntityTypeConfiguration<BatchMove>
{
    public void Configure(EntityTypeBuilder<BatchMove> b)
    {
        b.ToTable("batch_moves", t => t.HasCheckConstraint("ck_batch_moves_quantity", "quantity <> 0"));
        b.HasKey(x => x.Id);
        b.Property(x => x.Quantity).HasPrecision(19, 4);
        b.HasIndex(x => new { x.BatchId, x.Date });
        b.HasIndex(x => x.DocumentId);
        b.HasOne<StockDocument>().WithMany().HasForeignKey(x => x.DocumentId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<StockBatch>().WithMany().HasForeignKey(x => x.BatchId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Item>().WithMany().HasForeignKey(x => x.ItemId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Warehouse>().WithMany().HasForeignKey(x => x.WarehouseId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class StockBalanceConfiguration : IEntityTypeConfiguration<StockBalance>
{
    public void Configure(EntityTypeBuilder<StockBalance> b)
    {
        b.ToTable("stock_balances", t => t.HasCheckConstraint(
            "ck_stock_balances_not_negative", "quantity >= 0 AND value >= 0 AND (quantity > 0 OR value = 0)"));
        b.HasKey(x => x.Id);
        b.Property(x => x.Quantity).HasPrecision(19, 4);
        b.Property(x => x.Value).HasPrecision(19, 4);
        b.Ignore(x => x.AverageCost);
        b.HasIndex(x => new { x.ItemId, x.WarehouseId }).IsUnique();
        b.HasIndex(x => x.WarehouseId);
        b.HasOne<Item>().WithMany().HasForeignKey(x => x.ItemId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Warehouse>().WithMany().HasForeignKey(x => x.WarehouseId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class StockMoveConfiguration : IEntityTypeConfiguration<StockMove>
{
    public void Configure(EntityTypeBuilder<StockMove> b)
    {
        b.ToTable("stock_moves", t => t.HasCheckConstraint("ck_stock_moves_after", "(quantity <> 0) = (kind <> 'CostChange') AND quantity_after >= 0 AND value_after >= 0"));
        b.HasKey(x => x.Id);
        b.Property(x => x.DocumentNumber).HasMaxLength(20).IsRequired();
        b.Property(x => x.Kind).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Quantity).HasPrecision(19, 4);
        b.Property(x => x.Value).HasPrecision(19, 4);
        b.Property(x => x.QuantityAfter).HasPrecision(19, 4);
        b.Property(x => x.ValueAfter).HasPrecision(19, 4);
        b.HasIndex(x => new { x.ItemId, x.WarehouseId, x.Date });
        b.HasIndex(x => x.DocumentId);
        b.HasOne<StockDocument>().WithMany().HasForeignKey(x => x.DocumentId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Item>().WithMany().HasForeignKey(x => x.ItemId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Warehouse>().WithMany().HasForeignKey(x => x.WarehouseId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class InvDocumentCounterConfiguration : IEntityTypeConfiguration<InvDocumentCounter>
{
    public void Configure(EntityTypeBuilder<InvDocumentCounter> b)
    {
        b.ToTable("document_counters");
        b.HasKey(x => x.Series);
        b.Property(x => x.Series).HasMaxLength(30);
    }
}
