using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Zen36.Modules.Hr.Domain;

namespace Zen36.Modules.Hr.Infrastructure.Configurations;

// Freeze and no-delete triggers are hand-written SQL (db/postgres/migrations/hr/002_hr_guards.sql).
internal sealed class EmployeeConfiguration : IEntityTypeConfiguration<Employee>
{
    public void Configure(EntityTypeBuilder<Employee> b)
    {
        b.ToTable("employees", t => t.HasCheckConstraint("ck_employees_values", "basic_salary >= 0 AND (exit_date IS NULL OR exit_date >= hire_date)"));
        b.HasKey(x => x.Id);
        b.Property(x => x.Code).HasMaxLength(20).IsRequired();
        b.Property(x => x.Name).HasMaxLength(200).IsRequired();
        b.Property(x => x.Department).HasMaxLength(100);
        b.Property(x => x.JobTitle).HasMaxLength(100);
        b.Property(x => x.BasicSalary).HasPrecision(19, 4);
        b.Property(x => x.UserName).HasMaxLength(100);
        b.Property(x => x.Phone).HasMaxLength(20);
        b.Property(x => x.DeviceNumber).HasMaxLength(20);
        b.Property(x => x.KraPin).HasMaxLength(11);
        b.Property(x => x.IdNumber).HasMaxLength(20);
        b.Property(x => x.NssfNumber).HasMaxLength(20);
        b.Property(x => x.ShaNumber).HasMaxLength(20);
        b.HasIndex(x => x.Code).IsUnique();
        b.Property(x => x.PreviousCode).HasMaxLength(20);
        b.HasIndex(x => x.PreviousCode).IsUnique();
        b.HasIndex(x => x.UserName).IsUnique();
        b.HasIndex(x => x.Phone).IsUnique();
        b.HasIndex(x => x.DeviceNumber).IsUnique();
        b.HasMany(x => x.PayItems).WithOne().HasForeignKey(p => p.EmployeeId).OnDelete(DeleteBehavior.Cascade);
        b.Navigation(x => x.PayItems).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class EmployeePayItemConfiguration : IEntityTypeConfiguration<EmployeePayItem>
{
    public void Configure(EntityTypeBuilder<EmployeePayItem> b)
    {
        b.ToTable("employee_pay_items");
        b.Property(x => x.Id).ValueGeneratedNever(); // ids made in code: new rows on a tracked parent are inserts
        b.HasKey(x => x.Id);
        b.Property(x => x.PayItemCode).HasMaxLength(20).IsRequired();
        b.Property(x => x.Amount).HasPrecision(19, 4);
        b.HasIndex(x => new { x.EmployeeId, x.PayItemCode }).IsUnique();
    }
}

internal sealed class PayItemConfiguration : IEntityTypeConfiguration<PayItem>
{
    public void Configure(EntityTypeBuilder<PayItem> b)
    {
        b.ToTable("pay_items");
        b.HasKey(x => x.Id);
        b.Property(x => x.Code).HasMaxLength(20).IsRequired();
        b.Property(x => x.Name).HasMaxLength(200).IsRequired();
        b.Property(x => x.Kind).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Method).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Basis).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Tax).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.ExpenseAccountCode).HasMaxLength(20);
        b.Property(x => x.LiabilityAccountCode).HasMaxLength(20);
        b.HasIndex(x => x.Code).IsUnique();
        b.HasMany(x => x.Rates).WithOne().HasForeignKey(r => r.PayItemId).OnDelete(DeleteBehavior.Cascade);
        b.Navigation(x => x.Rates).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class PayItemRateConfiguration : IEntityTypeConfiguration<PayItemRate>
{
    public void Configure(EntityTypeBuilder<PayItemRate> b)
    {
        b.ToTable("pay_item_rates", t => t.HasCheckConstraint("ck_pay_item_rates_values", "(rate IS NULL OR rate BETWEEN 0 AND 100) AND (cap IS NULL OR cap >= 0) AND (relief IS NULL OR relief >= 0) AND (minimum IS NULL OR minimum >= 0) AND (amount IS NULL OR amount > 0)"));
        b.Property(x => x.Id).ValueGeneratedNever(); // ids made in code: new rows on a tracked parent are inserts
        b.HasKey(x => x.Id);
        b.Property(x => x.Rate).HasPrecision(9, 4);
        b.Property(x => x.Cap).HasPrecision(19, 4);
        b.Property(x => x.Relief).HasPrecision(19, 4);
        b.Property(x => x.Minimum).HasPrecision(19, 4);
        b.Property(x => x.Amount).HasPrecision(19, 4);
        b.HasIndex(x => new { x.PayItemId, x.EffectiveFrom }).IsUnique();
        b.HasMany(x => x.Bands).WithOne().HasForeignKey(x => x.RateId).OnDelete(DeleteBehavior.Cascade);
        b.Navigation(x => x.Bands).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class PayItemBandConfiguration : IEntityTypeConfiguration<PayItemBand>
{
    public void Configure(EntityTypeBuilder<PayItemBand> b)
    {
        b.ToTable("pay_item_bands", t => t.HasCheckConstraint("ck_pay_item_bands_values", "from_amount >= 0 AND rate BETWEEN 0 AND 100"));
        b.Property(x => x.Id).ValueGeneratedNever(); // ids made in code: lines added to a saved parent are inserts
        b.HasKey(x => x.Id);
        b.Property(x => x.FromAmount).HasPrecision(19, 4);
        b.Property(x => x.Rate).HasPrecision(9, 4);
        b.HasIndex(x => new { x.RateId, x.LineNo }).IsUnique();
    }
}

internal sealed class PayrollRunConfiguration : IEntityTypeConfiguration<PayrollRun>
{
    public void Configure(EntityTypeBuilder<PayrollRun> b)
    {
        b.ToTable("payroll_runs", t => t.HasCheckConstraint("ck_payroll_runs_dates", "EXTRACT(DAY FROM period) = 1 AND pay_date >= period"));
        b.HasKey(x => x.Id);
        b.Property(x => x.Number).HasMaxLength(20).IsRequired();
        b.Property(x => x.GrossTotal).HasPrecision(19, 4);
        b.Property(x => x.DeductionsTotal).HasPrecision(19, 4);
        b.Property(x => x.EmployerCostTotal).HasPrecision(19, 4);
        b.Property(x => x.NetTotal).HasPrecision(19, 4);
        b.Property(x => x.PostingError).HasMaxLength(PayrollRun.PostingErrorMaxLength);
        b.Ignore(x => x.IsPosted);
        b.Ignore(x => x.ReadyToPost);
        b.HasIndex(x => x.Number).IsUnique();
        b.HasIndex(x => x.Period).IsUnique().HasFilter("status <> 'Rejected' AND departure_id IS NULL");
        b.HasIndex(x => new { x.DepartureId, x.Period }).IsUnique().HasFilter("status <> 'Rejected' AND departure_id IS NOT NULL");
        b.HasOne<Departure>().WithMany().HasForeignKey(x => x.DepartureId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.Payslips).WithOne().HasForeignKey(p => p.RunId).OnDelete(DeleteBehavior.Cascade);
        b.Navigation(x => x.Payslips).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class PayslipConfiguration : IEntityTypeConfiguration<Payslip>
{
    public void Configure(EntityTypeBuilder<Payslip> b)
    {
        b.ToTable("payslips", t => t.HasCheckConstraint("ck_payslips_net", "net = gross - deductions AND net >= 0"));
        b.Property(x => x.Id).ValueGeneratedNever(); // ids made in code: new rows on a tracked parent are inserts
        b.HasKey(x => x.Id);
        b.Property(x => x.EmployeeCode).HasMaxLength(20).IsRequired();
        b.Property(x => x.EmployeeName).HasMaxLength(200).IsRequired();
        b.Property(x => x.Basic).HasPrecision(19, 4);
        b.Property(x => x.FullBasic).HasPrecision(19, 4);
        b.Property(x => x.WorkingDays).HasPrecision(7, 2);
        b.Property(x => x.NotEmployedDays).HasPrecision(7, 2);
        b.Property(x => x.UnpaidLeaveDays).HasPrecision(7, 2);
        b.Property(x => x.AbsentDays).HasPrecision(7, 2);
        b.Property(x => x.SuspendedDays).HasPrecision(7, 2);
        b.Property(x => x.Gross).HasPrecision(19, 4);
        b.Property(x => x.Taxable).HasPrecision(19, 4);
        b.Property(x => x.Deductions).HasPrecision(19, 4);
        b.Property(x => x.EmployerCost).HasPrecision(19, 4);
        b.Property(x => x.Net).HasPrecision(19, 4);
        b.HasIndex(x => new { x.RunId, x.EmployeeId }).IsUnique();
        b.HasIndex(x => x.EmployeeId);
        b.HasMany(x => x.Lines).WithOne().HasForeignKey(l => l.PayslipId).OnDelete(DeleteBehavior.Cascade);
        b.Navigation(x => x.Lines).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class PayslipLineConfiguration : IEntityTypeConfiguration<PayslipLine>
{
    public void Configure(EntityTypeBuilder<PayslipLine> b)
    {
        b.ToTable("payslip_lines", t => t.HasCheckConstraint("ck_payslip_lines_amount", "amount >= 0"));
        b.Property(x => x.Id).ValueGeneratedNever(); // ids made in code: lines added to a saved parent are inserts
        b.HasKey(x => x.Id);
        b.Property(x => x.PayItemCode).HasMaxLength(20).IsRequired();
        b.Property(x => x.PayItemName).HasMaxLength(200).IsRequired();
        b.Property(x => x.Kind).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Amount).HasPrecision(19, 4);
        b.Property(x => x.ExpenseAccountCode).HasMaxLength(20);
        b.Property(x => x.LiabilityAccountCode).HasMaxLength(20);
        b.HasIndex(x => new { x.PayslipId, x.LineNo }).IsUnique();
    }
}

internal sealed class HrDocumentCounterConfiguration : IEntityTypeConfiguration<HrDocumentCounter>
{
    public void Configure(EntityTypeBuilder<HrDocumentCounter> b)
    {
        b.ToTable("document_counters");
        b.HasKey(x => x.Series);
        b.Property(x => x.Series).HasMaxLength(30);
    }
}
