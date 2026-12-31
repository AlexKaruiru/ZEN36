using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Zen36.Modules.Sales.Domain;

namespace Zen36.Modules.Sales.Infrastructure.Configurations;

// What is fixed once a quote is decided is hand-written SQL (db/postgres/migrations/sales/008).
internal sealed class SalesQuoteConfiguration : IEntityTypeConfiguration<SalesQuote>
{
    public void Configure(EntityTypeBuilder<SalesQuote> b)
    {
        b.ToTable("sales_quotes", t =>
        {
            t.HasCheckConstraint("ck_sales_quotes_dates", "valid_until >= quote_date");
            t.HasCheckConstraint("ck_sales_quotes_outcome", "(outcome = 'Ordered') = (order_id IS NOT NULL) AND (outcome = 'Declined') = (decline_reason IS NOT NULL)");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Number).HasMaxLength(20).IsRequired();
        b.Property(x => x.CustomerCode).HasMaxLength(20);
        b.Property(x => x.CustomerName).HasMaxLength(200).IsRequired();
        b.Property(x => x.CurrencyCode).HasMaxLength(3).IsRequired();
        b.Property(x => x.Reference).HasMaxLength(50);
        b.Property(x => x.Notes).HasMaxLength(500);
        b.Property(x => x.Outcome).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.DeclineReason).HasMaxLength(200);
        b.Property(x => x.OrderNumber).HasMaxLength(20);
        b.Property(x => x.NetTotal).HasPrecision(19, 4);
        b.Property(x => x.TaxTotal).HasPrecision(19, 4);
        b.HasIndex(x => x.Number).IsUnique();
        b.HasIndex(x => x.OrderId).IsUnique();
        b.HasIndex(x => new { x.Outcome, x.ValidUntil });
        b.HasMany(x => x.Lines).WithOne().HasForeignKey(l => l.QuoteId).OnDelete(DeleteBehavior.Cascade);
        b.Navigation(x => x.Lines).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class SalesQuoteLineConfiguration : IEntityTypeConfiguration<SalesQuoteLine>
{
    public void Configure(EntityTypeBuilder<SalesQuoteLine> b)
    {
        b.ToTable("sales_quote_lines", t => t.HasCheckConstraint("ck_sales_quote_lines_amounts", "quantity > 0 AND base_price >= 0 AND discount_percent BETWEEN 0 AND 100 AND unit_price >= 0"));
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever(); // ids made in code: lines added to a saved parent are inserts
        b.Property(x => x.ItemCode).HasMaxLength(30);
        b.Property(x => x.IncomeAccountCode).HasMaxLength(20).IsRequired();
        b.Property(x => x.Description).HasMaxLength(200).IsRequired();
        b.Property(x => x.Quantity).HasPrecision(19, 4);
        b.Property(x => x.BasePrice).HasPrecision(19, 6);
        b.Property(x => x.DiscountPercent).HasPrecision(5, 2);
        b.Property(x => x.UnitPrice).HasPrecision(19, 6);
        b.Property(x => x.AgreedPrice).HasPrecision(19, 6);
        b.Property(x => x.TaxCode).HasMaxLength(20);
        b.Property(x => x.OfferCode).HasMaxLength(20);
        b.Property(x => x.OfferName).HasMaxLength(60);
        b.Property(x => x.Net).HasPrecision(19, 4);
        b.Property(x => x.Tax).HasPrecision(19, 4);
        b.HasIndex(x => new { x.QuoteId, x.LineNo }).IsUnique();
    }
}

internal sealed class PriceListConfiguration : IEntityTypeConfiguration<PriceList>
{
    public void Configure(EntityTypeBuilder<PriceList> b)
    {
        b.ToTable("price_lists", t => t.HasCheckConstraint("ck_price_lists_default", "is_active OR NOT is_default"));
        b.HasKey(x => x.Id);
        b.Property(x => x.Code).HasMaxLength(20).IsRequired();
        b.Property(x => x.Name).HasMaxLength(100).IsRequired();
        b.Property(x => x.CurrencyCode).HasMaxLength(3).IsRequired();
        b.HasIndex(x => x.Code).IsUnique();
        b.HasIndex(x => x.CurrencyCode).IsUnique().HasFilter("is_default").HasDatabaseName("ux_price_lists_default");
        b.HasMany(x => x.Prices).WithOne().HasForeignKey(p => p.PriceListId).OnDelete(DeleteBehavior.Cascade);
        b.Navigation(x => x.Prices).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class ListPriceConfiguration : IEntityTypeConfiguration<ListPrice>
{
    public void Configure(EntityTypeBuilder<ListPrice> b)
    {
        b.ToTable("list_prices", t => t.HasCheckConstraint("ck_list_prices_values", "min_quantity >= 0 AND unit_price >= 0"));
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.ItemCode).HasMaxLength(30).IsRequired();
        b.Property(x => x.MinQuantity).HasPrecision(19, 4);
        b.Property(x => x.UnitPrice).HasPrecision(19, 6);
        b.HasIndex(x => new { x.PriceListId, x.ItemCode, x.MinQuantity, x.EffectiveFrom }).IsUnique();
    }
}

internal sealed class CustomerTermsConfiguration : IEntityTypeConfiguration<CustomerTerms>
{
    public void Configure(EntityTypeBuilder<CustomerTerms> b)
    {
        b.ToTable("customer_terms", t => t.HasCheckConstraint("ck_customer_terms_discount", "discount_percent BETWEEN 0 AND 100"));
        b.HasKey(x => x.Id);
        b.Property(x => x.CustomerCode).HasMaxLength(20).IsRequired();
        b.Property(x => x.DiscountPercent).HasPrecision(5, 2);
        b.HasIndex(x => x.CustomerCode).IsUnique();
        b.HasOne<PriceList>().WithMany().HasForeignKey(x => x.PriceListId).OnDelete(DeleteBehavior.Restrict);
    }
}
