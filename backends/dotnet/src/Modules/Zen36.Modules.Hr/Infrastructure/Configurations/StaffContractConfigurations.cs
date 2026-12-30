using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Zen36.Modules.Hr.Domain;

namespace Zen36.Modules.Hr.Infrastructure.Configurations;

internal sealed class StaffContractConfiguration : IEntityTypeConfiguration<StaffContract>
{
    public void Configure(EntityTypeBuilder<StaffContract> b)
    {
        b.ToTable("staff_contracts", t => t.HasCheckConstraint(
            "ck_staff_contracts_dates", "(ends_on IS NULL) = (kind = 'Permanent') AND (ends_on IS NULL OR ends_on >= starts_on) AND (probation_ends_on IS NULL OR probation_ends_on >= starts_on)"));
        b.Property(x => x.Number).HasMaxLength(20).IsRequired();
        b.Property(x => x.EmployeeCode).HasMaxLength(20).IsRequired();
        b.Property(x => x.EmployeeName).HasMaxLength(200).IsRequired();
        b.Property(x => x.Kind).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Note).HasMaxLength(StaffContract.MaxText);
        b.Property(x => x.ConfirmedBy).HasMaxLength(100);
        b.Property(x => x.CancelledBy).HasMaxLength(100);
        b.Property(x => x.CancelReason).HasMaxLength(StaffContract.MaxText);
        b.Ignore(x => x.Counts);
        b.Ignore(x => x.WaitsForConfirmation);
        b.HasOne<Employee>().WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => x.Number).IsUnique();
        b.HasIndex(x => new { x.EmployeeId, x.StartsOn }).IsUnique().HasFilter("cancelled_at IS NULL");
    }
}

internal sealed class SuspensionConfiguration : IEntityTypeConfiguration<Suspension>
{
    public void Configure(EntityTypeBuilder<Suspension> b)
    {
        b.ToTable("suspensions", t => t.HasCheckConstraint(
            "ck_suspensions_values", "pay_percent BETWEEN 0 AND 100 AND (ended_on IS NULL OR ended_on >= from_date) AND (ended_on IS NULL) = (outcome IS NULL)"));
        b.Property(x => x.Number).HasMaxLength(20).IsRequired();
        b.Property(x => x.EmployeeCode).HasMaxLength(20).IsRequired();
        b.Property(x => x.EmployeeName).HasMaxLength(200).IsRequired();
        b.Property(x => x.Reason).HasMaxLength(Suspension.MaxText).IsRequired();
        b.Property(x => x.Outcome).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.EndNote).HasMaxLength(Suspension.MaxText);
        b.Property(x => x.EndedBy).HasMaxLength(100);
        b.Property(x => x.CancelledBy).HasMaxLength(100);
        b.Property(x => x.CancelReason).HasMaxLength(Suspension.MaxText);
        b.Ignore(x => x.UnpaidPart);
        b.HasOne<Employee>().WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => x.Number).IsUnique();
        b.HasIndex(x => x.EmployeeId).IsUnique().HasFilter("ended_on IS NULL AND cancelled_at IS NULL");
    }
}

internal sealed class ContractFileConfiguration : IEntityTypeConfiguration<ContractFile>
{
    public void Configure(EntityTypeBuilder<ContractFile> b)
    {
        b.ToTable("contract_files", t => t.HasCheckConstraint("ck_contract_files_template_named", "(contract_id IS NULL) = (name IS NOT NULL) AND size_bytes > 0"));
        b.Property(x => x.Name).HasMaxLength(ContractFile.MaxName);
        b.Property(x => x.FileName).HasMaxLength(ContractFile.MaxName).IsRequired();
        b.Property(x => x.ContentType).HasMaxLength(100).IsRequired();
        b.HasOne<StaffContract>().WithMany().HasForeignKey(x => x.ContractId).OnDelete(DeleteBehavior.Restrict);
    }
}
