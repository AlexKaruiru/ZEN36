using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.Extensions.Options;
using Npgsql;
using Zen36.Infrastructure.Common.Persistence;
using Zen36.Modules.Tax.Application;
using Zen36.Modules.Tax.Domain;
using Zen36.SharedKernel;

namespace Zen36.Modules.Tax.Infrastructure;

internal sealed class EfTaxRepository(TaxDbContext db) : ITaxRepository
{
    public async Task<List<T>> ListAsync<T>(System.Linq.Expressions.Expression<Func<T, bool>>? where, CancellationToken cancellationToken)
        where T : Entity
    {
        IQueryable<T> query = db.Set<T>();
        return await (where is null ? query : query.Where(where)).ToListAsync(cancellationToken);
    }

    public void Add<T>(T entity)
        where T : Entity => db.Set<T>().Add(entity);
}

internal sealed class EfTaxUnitOfWork(TaxDbContext db) : ITaxUnitOfWork
{
    public Task SaveChangesAsync(CancellationToken cancellationToken) => db.SaveChangesAsync(cancellationToken);

    public async Task<bool> TrySaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            db.ChangeTracker.Clear();
            return false;
        }
    }
}

/// <summary>Mode Off: nothing is sent. Mode Simulate: made-up control numbers for testing. Live OSCU/VSCU is not built yet.</summary>
internal sealed class ConfiguredEtimsGateway(IOptions<TaxOptions> options) : IEtimsGateway
{
    private static int counter;

    public bool Enabled => string.Equals(options.Value.Etims.Mode, "Simulate", StringComparison.OrdinalIgnoreCase);

    public bool Simulated => Enabled; // the only way of sending there is today

    public Task<Result<EtimsReceipt>> SendAsync(EtimsInvoice invoice, CancellationToken cancellationToken)
    {
        if (!Enabled)
        {
            return Task.FromResult<Result<EtimsReceipt>>(TaxErrors.EtimsOff);
        }

        var no = Interlocked.Increment(ref counter);
        return Task.FromResult(Result<EtimsReceipt>.Success(new($"SIM-{invoice.Date:yyyyMMdd}-{no:000000}", $"SIMULATED-{invoice.Number}")));
    }
}

internal sealed class TaxObligationConfiguration : IEntityTypeConfiguration<TaxObligation>
{
    public void Configure(EntityTypeBuilder<TaxObligation> b)
    {
        b.ToTable("obligations", t => t.HasCheckConstraint("ck_obligations_due_day", "due_day BETWEEN 1 AND 28"));
        b.Property(x => x.Code).HasMaxLength(20);
        b.Property(x => x.Name).HasMaxLength(100);
        b.HasIndex(x => x.Code).IsUnique();
    }
}

internal sealed class TaxReturnConfiguration : IEntityTypeConfiguration<TaxReturn>
{
    public void Configure(EntityTypeBuilder<TaxReturn> b)
    {
        b.ToTable("returns", t => t.HasCheckConstraint("ck_returns_period", "month BETWEEN 1 AND 12 AND payable >= 0 AND credit_carried_forward >= 0"));
        b.Ignore(x => x.Period);
        b.Property(x => x.ObligationCode).HasMaxLength(20);
        foreach (var p in new[] { nameof(TaxReturn.TaxableSales), nameof(TaxReturn.ZeroRatedSales), nameof(TaxReturn.ExemptSales), nameof(TaxReturn.OutputTax),
            nameof(TaxReturn.TaxablePurchases), nameof(TaxReturn.InputTax), nameof(TaxReturn.WithholdingCredits), nameof(TaxReturn.CreditBroughtForward),
            nameof(TaxReturn.Payable), nameof(TaxReturn.CreditCarriedForward) })
        {
            b.Property(p).HasPrecision(19, 2);
        }

        b.Property(x => x.AcknowledgementNo).HasMaxLength(50);
        b.Property(x => x.FiledBy).HasMaxLength(100);
        b.Property(x => x.PaymentReference).HasMaxLength(50);
        b.HasIndex(x => new { x.ObligationCode, x.Year, x.Month }).IsUnique();
        b.HasOne<TaxObligation>().WithMany().HasForeignKey(x => x.ObligationCode).HasPrincipalKey(o => o.Code).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class WithholdingCertificateConfiguration : IEntityTypeConfiguration<WithholdingCertificate>
{
    public void Configure(EntityTypeBuilder<WithholdingCertificate> b)
    {
        b.ToTable("withholding_certificates", t => t.HasCheckConstraint("ck_withholding_certificates_amounts", "gross_amount > 0 AND tax_withheld > 0 AND tax_withheld <= gross_amount"));
        b.Property(x => x.CertificateNo).HasMaxLength(50);
        b.Property(x => x.PartyPin).HasMaxLength(20);
        b.Property(x => x.PartyName).HasMaxLength(200);
        b.Property(x => x.InvoiceNumber).HasMaxLength(50);
        b.Property(x => x.GrossAmount).HasPrecision(19, 2);
        b.Property(x => x.TaxWithheld).HasPrecision(19, 2);
        b.Property(x => x.VoidedBy).HasMaxLength(100);
        b.Property(x => x.VoidReason).HasMaxLength(200);
        b.HasIndex(x => new { x.Direction, x.CertificateNo }).IsUnique().HasFilter("voided_at IS NULL");
        b.HasIndex(x => x.Date);
    }
}

internal sealed class EtimsDocumentConfiguration : IEntityTypeConfiguration<EtimsDocument>
{
    public void Configure(EntityTypeBuilder<EtimsDocument> b)
    {
        b.ToTable("etims_documents");
        b.Property(x => x.DocumentNumber).HasMaxLength(30);
        b.Property(x => x.CustomerName).HasMaxLength(200);
        b.Property(x => x.CustomerPin).HasMaxLength(20);
        b.Property(x => x.Net).HasPrecision(19, 2);
        b.Property(x => x.Tax).HasPrecision(19, 2);
        b.Property(x => x.LastError).HasMaxLength(500);
        b.Property(x => x.ControlNumber).HasMaxLength(100);
        b.Property(x => x.Signature).HasMaxLength(500);
        b.HasIndex(x => x.DocumentNumber).IsUnique();
        b.HasIndex(x => new { x.Status, x.Date });
    }
}
