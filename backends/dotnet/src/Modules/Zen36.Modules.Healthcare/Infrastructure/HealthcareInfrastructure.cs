using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Npgsql;
using Zen36.Modules.Healthcare.Application;
using Zen36.Modules.Healthcare.Domain;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Healthcare.Infrastructure;

internal sealed class EfHospitalRepository(HealthcareDbContext db) : IHospitalRepository
{
    public async Task<List<T>> ListAsync<T>(System.Linq.Expressions.Expression<Func<T, bool>>? where, CancellationToken cancellationToken)
        where T : Entity
    {
        IQueryable<T> query = db.Set<T>();
        return await (where is null ? query : query.Where(where)).ToListAsync(cancellationToken);
    }

    public async Task<List<T>> NewestAsync<T>(System.Linq.Expressions.Expression<Func<T, bool>>? where, int take, CancellationToken cancellationToken)
        where T : AuditableEntity
    {
        IQueryable<T> query = db.Set<T>();
        return await (where is null ? query : query.Where(where)).OrderByDescending(x => x.CreatedAt).Take(take).ToListAsync(cancellationToken);
    }

    public void Add<T>(T entity)
        where T : Entity => db.Set<T>().Add(entity);

    public void Remove<T>(T entity)
        where T : Entity => db.Set<T>().Remove(entity);
}

internal sealed class EfHospitalUnitOfWork(HealthcareDbContext db) : IHospitalUnitOfWork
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

internal sealed class PayerConfiguration : IEntityTypeConfiguration<Payer>
{
    public void Configure(EntityTypeBuilder<Payer> b)
    {
        b.ToTable("payers", t => t.HasCheckConstraint("ck_payers_co_pay", "co_pay_percent BETWEEN 0 AND 100"));
        b.Property(x => x.Code).HasMaxLength(20);
        b.Property(x => x.Name).HasMaxLength(200);
        b.Property(x => x.CoPayPercent).HasPrecision(5, 2);
        b.HasIndex(x => x.Code).IsUnique();
    }
}

internal sealed class MedicalServiceConfiguration : IEntityTypeConfiguration<MedicalService>
{
    public void Configure(EntityTypeBuilder<MedicalService> b)
    {
        b.ToTable("services", t => t.HasCheckConstraint("ck_services_price", "price >= 0"));
        b.Property(x => x.Code).HasMaxLength(30);
        b.Property(x => x.Name).HasMaxLength(200);
        b.Property(x => x.IncomeAccountCode).HasMaxLength(20);
        b.Property(x => x.Price).HasPrecision(19, 2);
        b.Property(x => x.ItemCode).HasMaxLength(30);
        b.HasIndex(x => x.Code).IsUnique();
        b.HasMany(x => x.Prices).WithOne().HasForeignKey(x => x.ServiceId).OnDelete(DeleteBehavior.Cascade);
        b.Navigation(x => x.Prices).UsePropertyAccessMode(PropertyAccessMode.Field).AutoInclude();
    }
}

internal sealed class PayerPriceConfiguration : IEntityTypeConfiguration<PayerPrice>
{
    public void Configure(EntityTypeBuilder<PayerPrice> b)
    {
        b.ToTable("payer_prices", t => t.HasCheckConstraint("ck_payer_prices_one", "(price IS NULL) = excluded AND (price IS NULL OR price >= 0)"));
        b.Property(x => x.Id).ValueGeneratedNever(); // ids made in code: new rows on a tracked parent are inserts
        b.Property(x => x.PayerCode).HasMaxLength(20);
        b.Property(x => x.Price).HasPrecision(19, 2);
        b.HasIndex(x => new { x.ServiceId, x.PayerCode }).IsUnique();
        b.HasOne<Payer>().WithMany().HasForeignKey(x => x.PayerCode).HasPrincipalKey(p => p.Code).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class WardConfiguration : IEntityTypeConfiguration<Ward>
{
    public void Configure(EntityTypeBuilder<Ward> b)
    {
        b.ToTable("wards", t => t.HasCheckConstraint("ck_wards_beds", "bed_count BETWEEN 1 AND 500"));
        b.Property(x => x.Code).HasMaxLength(20);
        b.Property(x => x.Name).HasMaxLength(100);
        b.Property(x => x.Gender).HasMaxLength(1);
        b.Property(x => x.BedServiceCode).HasMaxLength(30);
        b.Property(x => x.Branch).HasMaxLength(50);
        b.HasIndex(x => x.Code).IsUnique();
        b.HasOne<MedicalService>().WithMany().HasForeignKey(x => x.BedServiceCode).HasPrincipalKey(s => s.Code).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class PatientConfiguration : IEntityTypeConfiguration<Patient>
{
    public void Configure(EntityTypeBuilder<Patient> b)
    {
        b.ToTable("patients", t => t.HasCheckConstraint("ck_patients_gender", "gender IN ('M', 'F')"));
        b.Ignore(x => x.FullName);
        b.Property(x => x.PatientNo).HasMaxLength(20);
        b.Property(x => x.FirstName).HasMaxLength(100);
        b.Property(x => x.LastName).HasMaxLength(100);
        b.Property(x => x.Gender).HasMaxLength(1);
        b.Property(x => x.NationalId).HasMaxLength(30);
        b.Property(x => x.Phone).HasMaxLength(30);
        b.Property(x => x.NextOfKinName).HasMaxLength(200);
        b.Property(x => x.NextOfKinPhone).HasMaxLength(30);
        b.Property(x => x.CustomerCode).HasMaxLength(30);
        b.HasIndex(x => x.PatientNo).IsUnique();
        b.HasIndex(x => x.CustomerCode).IsUnique();
        b.HasIndex(x => x.NationalId);
        b.HasMany(x => x.Covers).WithOne().HasForeignKey(x => x.PatientId).OnDelete(DeleteBehavior.Cascade);
        b.Navigation(x => x.Covers).UsePropertyAccessMode(PropertyAccessMode.Field).AutoInclude();
    }
}

internal sealed class PatientCoverConfiguration : IEntityTypeConfiguration<PatientCover>
{
    public void Configure(EntityTypeBuilder<PatientCover> b)
    {
        b.ToTable("patient_covers");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.PayerCode).HasMaxLength(20);
        b.Property(x => x.MemberNo).HasMaxLength(50);
        b.HasIndex(x => new { x.PatientId, x.PayerCode }).IsUnique();
        b.HasOne<Payer>().WithMany().HasForeignKey(x => x.PayerCode).HasPrincipalKey(p => p.Code).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class AppointmentConfiguration : IEntityTypeConfiguration<Appointment>
{
    public void Configure(EntityTypeBuilder<Appointment> b)
    {
        b.ToTable("appointments", t => t.HasCheckConstraint("ck_appointments_minutes", "minutes BETWEEN 5 AND 480"));
        b.Ignore(x => x.EndsAt);
        b.Property(x => x.Clinician).HasMaxLength(100);
        b.Property(x => x.Reason).HasMaxLength(500);
        b.Property(x => x.Branch).HasMaxLength(50);
        b.Property(x => x.VisitNo).HasMaxLength(20);
        b.HasIndex(x => new { x.Clinician, x.StartsAt });
        b.HasOne<Patient>().WithMany().HasForeignKey(x => x.PatientId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class VisitConfiguration : IEntityTypeConfiguration<Visit>
{
    public void Configure(EntityTypeBuilder<Visit> b)
    {
        b.ToTable("visits");
        b.Ignore(x => x.IsOpen);
        b.Ignore(x => x.InBed);
        b.Property(x => x.VisitNo).HasMaxLength(20);
        b.Property(x => x.PayerCode).HasMaxLength(20);
        b.Property(x => x.MemberNo).HasMaxLength(50);
        b.Property(x => x.PreAuthNo).HasMaxLength(50);
        b.Property(x => x.Branch).HasMaxLength(50);
        b.Property(x => x.BedNo).HasMaxLength(10);
        b.HasIndex(x => x.VisitNo).IsUnique();
        b.HasIndex(x => x.PatientId).IsUnique().HasFilter("closed_at IS NULL").HasDatabaseName("ux_visits_one_open");
        b.HasIndex(x => new { x.WardId, x.BedNo }).IsUnique().HasFilter("admitted_at IS NOT NULL AND discharged_at IS NULL").HasDatabaseName("ux_visits_bed_taken");
        b.HasOne<Patient>().WithMany().HasForeignKey(x => x.PatientId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Payer>().WithMany().HasForeignKey(x => x.PayerCode).HasPrincipalKey(p => p.Code).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Ward>().WithMany().HasForeignKey(x => x.WardId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class VitalsConfiguration : IEntityTypeConfiguration<Vitals>
{
    public void Configure(EntityTypeBuilder<Vitals> b)
    {
        b.ToTable("vitals");
        b.Property(x => x.TemperatureC).HasPrecision(4, 1);
        b.Property(x => x.WeightKg).HasPrecision(6, 2);
        b.Property(x => x.HeightCm).HasPrecision(5, 1);
        b.Property(x => x.TakenBy).HasMaxLength(100);
        b.HasOne<Visit>().WithMany().HasForeignKey(x => x.VisitId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ClinicalNoteConfiguration : IEntityTypeConfiguration<ClinicalNote>
{
    public void Configure(EntityTypeBuilder<ClinicalNote> b)
    {
        b.ToTable("clinical_notes");
        b.Property(x => x.Text).HasMaxLength(8000);
        b.Property(x => x.WrittenBy).HasMaxLength(100);
        b.HasOne<Visit>().WithMany().HasForeignKey(x => x.VisitId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class DiagnosisConfiguration : IEntityTypeConfiguration<Diagnosis>
{
    public void Configure(EntityTypeBuilder<Diagnosis> b)
    {
        b.ToTable("diagnoses");
        b.Property(x => x.Icd10Code).HasMaxLength(8);
        b.Property(x => x.Description).HasMaxLength(300);
        b.Property(x => x.DiagnosedBy).HasMaxLength(100);
        b.HasIndex(x => new { x.VisitId, x.Icd10Code }).IsUnique();
        b.HasIndex(x => x.Icd10Code);
        b.HasOne<Visit>().WithMany().HasForeignKey(x => x.VisitId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ClinicalOrderConfiguration : IEntityTypeConfiguration<ClinicalOrder>
{
    public void Configure(EntityTypeBuilder<ClinicalOrder> b)
    {
        b.ToTable("orders", t => t.HasCheckConstraint("ck_orders_quantity", "quantity > 0"));
        b.Ignore(x => x.NeedsResult);
        b.Property(x => x.Quantity).HasPrecision(18, 3);
        b.Property(x => x.Instructions).HasMaxLength(1000);
        b.Property(x => x.OrderedBy).HasMaxLength(100);
        b.Property(x => x.Result).HasMaxLength(4000);
        b.Property(x => x.ResultBy).HasMaxLength(100);
        b.Property(x => x.VerifiedBy).HasMaxLength(100);
        b.Property(x => x.StockDocument).HasMaxLength(30);
        b.HasIndex(x => new { x.Department, x.Status });
        b.HasOne<Visit>().WithMany().HasForeignKey(x => x.VisitId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<MedicalService>().WithMany().HasForeignKey(x => x.ServiceId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ChargeConfiguration : IEntityTypeConfiguration<Charge>
{
    public void Configure(EntityTypeBuilder<Charge> b)
    {
        b.ToTable("charges", t => t.HasCheckConstraint("ck_charges_amounts", "quantity > 0 AND unit_price >= 0 AND payer_share >= 0"));
        b.Ignore(x => x.Amount);
        b.Ignore(x => x.PatientShare);
        b.Property(x => x.Description).HasMaxLength(200);
        b.Property(x => x.IncomeAccountCode).HasMaxLength(20);
        b.Property(x => x.Quantity).HasPrecision(18, 3);
        b.Property(x => x.UnitPrice).HasPrecision(19, 2);
        b.Property(x => x.PayerShare).HasPrecision(19, 2);
        b.HasIndex(x => x.VisitId);
        b.HasIndex(x => x.ChargedOn);
        b.HasOne<Visit>().WithMany().HasForeignKey(x => x.VisitId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<MedicalService>().WithMany().HasForeignKey(x => x.ServiceId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ClinicalOrder>().WithMany().HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class VisitInvoiceConfiguration : IEntityTypeConfiguration<VisitInvoice>
{
    public void Configure(EntityTypeBuilder<VisitInvoice> b)
    {
        b.ToTable("visit_invoices");
        b.Property(x => x.PayerCode).HasMaxLength(20);
        b.Property(x => x.InvoiceNumber).HasMaxLength(30);
        b.Property(x => x.Amount).HasPrecision(19, 2);
        b.Property(x => x.ClaimBatch).HasMaxLength(50);
        b.HasIndex(x => new { x.VisitId, x.Party }).IsUnique().HasFilter("rejected_on IS NULL");
        b.HasIndex(x => new { x.PayerCode, x.ClaimStatus, x.BilledOn });
        b.HasOne<Visit>().WithMany().HasForeignKey(x => x.VisitId).OnDelete(DeleteBehavior.Restrict);
    }
}
