using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Zen36.Modules.Ledger.Domain;

namespace Zen36.Modules.Ledger.Infrastructure.Configurations;

internal sealed class AccountConfiguration : IEntityTypeConfiguration<Account>
{
    public void Configure(EntityTypeBuilder<Account> b)
    {
        b.ToTable("accounts");
        b.HasKey(x => x.Id);
        b.Property(x => x.Code).HasMaxLength(20).IsRequired();
        b.Property(x => x.Name).HasMaxLength(200).IsRequired();
        b.Property(x => x.Type).HasConversion<string>().HasMaxLength(20);
        b.HasIndex(x => x.Code).IsUnique();
    }
}

internal sealed class PostingRuleConfiguration : IEntityTypeConfiguration<PostingRule>
{
    public void Configure(EntityTypeBuilder<PostingRule> b)
    {
        b.ToTable("posting_rules");
        b.HasKey(x => x.Id);
        b.Property(x => x.Code).HasMaxLength(PostingRule.CodeMaxLength).IsRequired();
        b.Property(x => x.Description).HasMaxLength(200).IsRequired();
        b.HasIndex(x => x.Code).IsUnique(); // includes soft-deleted rules: a code is never reused

        b.HasMany(x => x.Lines)
            .WithOne()
            .HasForeignKey(l => l.PostingRuleId)
            .OnDelete(DeleteBehavior.Cascade); // lines live and die with their rule (replaced on update)
        b.Navigation(x => x.Lines).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class PostingRuleLineConfiguration : IEntityTypeConfiguration<PostingRuleLine>
{
    public void Configure(EntityTypeBuilder<PostingRuleLine> b)
    {
        b.ToTable("posting_rule_lines");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever(); // ids made in code: replaced lines on a tracked rule are inserts, not updates
        b.Property(x => x.Side).HasConversion<string>().HasMaxLength(10);
        b.Property(x => x.AccountCode).HasMaxLength(20).IsRequired();
        b.Property(x => x.AmountKey).HasMaxLength(30).IsRequired();
        b.Property(x => x.Memo).HasMaxLength(200);
        b.HasIndex(x => new { x.PostingRuleId, x.LineNo }).IsUnique();
    }
}

internal sealed class FiscalPeriodConfiguration : IEntityTypeConfiguration<FiscalPeriod>
{
    public void Configure(EntityTypeBuilder<FiscalPeriod> b)
    {
        // No-overlap exclusion constraint and the closed-period trigger are hand-written SQL
        // (db/postgres/migrations/ledger/004_fiscal_period_guards.sql).
        b.ToTable("fiscal_periods", t => t.HasCheckConstraint("ck_fiscal_periods_dates", "end_date >= start_date"));
        b.HasKey(x => x.Id);
        b.Property(x => x.Code).HasMaxLength(20).IsRequired();
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        b.HasIndex(x => x.Code).IsUnique();
        b.HasIndex(x => x.StartDate);
    }
}

internal sealed class JournalEntryConfiguration : IEntityTypeConfiguration<JournalEntry>
{
    public void Configure(EntityTypeBuilder<JournalEntry> b)
    {
        b.ToTable("journal_entries");
        b.HasKey(x => x.Id);
        b.Property(x => x.Reference).HasMaxLength(50);
        b.Property(x => x.Description).HasMaxLength(500).IsRequired();
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.SourceModule).HasMaxLength(20).IsRequired();
        b.Property(x => x.IdempotencyKey).HasMaxLength(100);
        b.HasIndex(x => x.IdempotencyKey).IsUnique().HasFilter("idempotency_key IS NOT NULL");
        b.HasIndex(x => x.Number).IsUnique();
        b.HasIndex(x => x.EntryDate);
        b.Ignore(x => x.TotalDebit);
        b.Ignore(x => x.TotalCredit);

        b.HasMany(x => x.Lines)
            .WithOne()
            .HasForeignKey(l => l.JournalEntryId)
            .OnDelete(DeleteBehavior.Restrict);
        b.Navigation(x => x.Lines).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class JournalLineConfiguration : IEntityTypeConfiguration<JournalLine>
{
    public void Configure(EntityTypeBuilder<JournalLine> b)
    {
        b.ToTable("journal_lines", t =>
        {
            t.HasCheckConstraint("ck_journal_lines_one_side", "(debit > 0 AND credit = 0) OR (credit > 0 AND debit = 0)");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.AccountCode).HasMaxLength(20).IsRequired();
        b.Property(x => x.Debit).HasPrecision(19, 4);
        b.Property(x => x.Credit).HasPrecision(19, 4);
        b.Property(x => x.Memo).HasMaxLength(500);
        b.HasIndex(x => new { x.JournalEntryId, x.LineNo }).IsUnique();
        b.HasIndex(x => x.AccountId);
        b.HasOne<Account>().WithMany().HasForeignKey(x => x.AccountId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class JournalCounterConfiguration : IEntityTypeConfiguration<JournalCounter>
{
    public void Configure(EntityTypeBuilder<JournalCounter> b)
    {
        b.ToTable("journal_counters");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.HasData(new JournalCounter { Id = 1, LastNumber = 0 });
    }
}

internal sealed class TaxCodeConfiguration : IEntityTypeConfiguration<TaxCode>
{
    public void Configure(EntityTypeBuilder<TaxCode> b)
    {
        // Rate-fixed and no-delete triggers are hand-written SQL (db/postgres/migrations/ledger/007_tax_code_guards.sql).
        b.ToTable("tax_codes", t => t.HasCheckConstraint("ck_tax_codes_rate", "rate >= 0 AND rate <= 100"));
        b.HasKey(x => x.Id);
        b.Property(x => x.Code).HasMaxLength(TaxCode.CodeMaxLength).IsRequired();
        b.Property(x => x.Name).HasMaxLength(100).IsRequired();
        b.Property(x => x.Rate).HasPrecision(7, 4);
        b.Property(x => x.OutputAccountCode).HasMaxLength(20);
        b.Property(x => x.InputAccountCode).HasMaxLength(20);
        b.HasIndex(x => x.Code).IsUnique();
    }
}

internal sealed class CurrencyConfiguration : IEntityTypeConfiguration<Currency>
{
    public void Configure(EntityTypeBuilder<Currency> b)
    {
        // Base-fixed and no-delete triggers are hand-written SQL (db/postgres/migrations/ledger/009_currency_guards.sql).
        b.ToTable("currencies", t =>
        {
            t.HasCheckConstraint("ck_currencies_code", "code ~ '^[A-Z]{3}$'");
            t.HasCheckConstraint("ck_currencies_decimals", "decimal_places BETWEEN 0 AND 4");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Code).HasMaxLength(3).IsFixedLength(false).IsRequired();
        b.Property(x => x.Name).HasMaxLength(100).IsRequired();
        // code is unique through the alternate key (ak_currencies_code) that exchange_rates.currency_code references.
        b.HasIndex(x => x.IsBase).IsUnique().HasFilter("is_base").HasDatabaseName("ux_currencies_one_base");
    }
}

internal sealed class ExchangeRateConfiguration : IEntityTypeConfiguration<ExchangeRate>
{
    public void Configure(EntityTypeBuilder<ExchangeRate> b)
    {
        b.ToTable("exchange_rates", t => t.HasCheckConstraint("ck_exchange_rates_rate", "rate > 0"));
        b.HasKey(x => x.Id);
        b.Property(x => x.CurrencyCode).HasMaxLength(3).IsRequired();
        b.Property(x => x.Rate).HasPrecision(18, ExchangeRate.RateDecimals);
        b.HasOne<Currency>().WithMany().HasForeignKey(x => x.CurrencyCode).HasPrincipalKey(c => c.Code).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.CurrencyCode, x.RateDate }).IsUnique();
    }
}

internal sealed class DocumentCounterConfiguration : IEntityTypeConfiguration<DocumentCounter>
{
    public void Configure(EntityTypeBuilder<DocumentCounter> b)
    {
        b.ToTable("document_counters");
        b.HasKey(x => x.Series);
        b.Property(x => x.Series).HasMaxLength(30);
    }
}

internal sealed class CustomerConfiguration : IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> b)
    {
        b.ToTable("customers", t => t.HasCheckConstraint("ck_customers_terms", "payment_terms_days BETWEEN 0 AND 365 AND (credit_limit IS NULL OR credit_limit >= 0)"));
        b.HasKey(x => x.Id);
        b.Property(x => x.Code).HasMaxLength(Customer.CodeMaxLength).IsRequired();
        b.Property(x => x.Name).HasMaxLength(200).IsRequired();
        b.Property(x => x.CurrencyCode).HasMaxLength(3).IsRequired();
        b.Property(x => x.ReceivableAccountCode).HasMaxLength(20).IsRequired();
        b.Property(x => x.CreditLimit).HasPrecision(19, 4);
        b.Property(x => x.TaxNumber).HasMaxLength(30);
        b.Property(x => x.Email).HasMaxLength(200);
        b.HasIndex(x => x.Code).IsUnique();
        b.HasOne<Currency>().WithMany().HasForeignKey(x => x.CurrencyCode).HasPrincipalKey(c => c.Code).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ArInvoiceConfiguration : IEntityTypeConfiguration<ArInvoice>
{
    public void Configure(EntityTypeBuilder<ArInvoice> b)
    {
        // Posted-invoice and no-delete triggers are hand-written SQL (db/postgres/migrations/ledger/011_receivables_guards.sql).
        b.ToTable("ar_invoices", t =>
        {
            t.HasCheckConstraint("ck_ar_invoices_totals", "gross_total = net_total + tax_total AND gross_total > 0");
            t.HasCheckConstraint("ck_ar_invoices_paid", "amount_paid >= 0 AND amount_paid <= gross_total");
            t.HasCheckConstraint("ck_ar_invoices_credited", "amount_credited >= 0 AND amount_credited <= gross_total");
            t.HasCheckConstraint("ck_ar_invoices_due", "due_date >= invoice_date");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Number).HasMaxLength(20).IsRequired();
        b.Property(x => x.CustomerCode).HasMaxLength(Customer.CodeMaxLength).IsRequired();
        b.Property(x => x.CurrencyCode).HasMaxLength(3).IsRequired();
        b.Property(x => x.Reference).HasMaxLength(50);
        b.Property(x => x.Description).HasMaxLength(200).IsRequired();
        b.Property(x => x.NetTotal).HasPrecision(19, 4);
        b.Property(x => x.TaxTotal).HasPrecision(19, 4);
        b.Property(x => x.GrossTotal).HasPrecision(19, 4);
        b.Property(x => x.AmountPaid).HasPrecision(19, 4);
        b.Property(x => x.AmountCredited).HasPrecision(19, 4);
        b.Property(x => x.ExchangeRate).HasPrecision(18, Domain.ExchangeRate.RateDecimals);
        b.Ignore(x => x.Outstanding);
        b.Ignore(x => x.IsPosted);
        b.HasIndex(x => x.Number).IsUnique();
        b.HasIndex(x => new { x.CustomerId, x.InvoiceDate });
        b.HasOne<Customer>().WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
        b.Property(x => x.SourceModule).HasMaxLength(20);
        b.HasMany(x => x.Lines).WithOne().HasForeignKey(l => l.ArInvoiceId).OnDelete(DeleteBehavior.Cascade);
        b.Navigation(x => x.Lines).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class ArInvoiceLineConfiguration : IEntityTypeConfiguration<ArInvoiceLine>
{
    public void Configure(EntityTypeBuilder<ArInvoiceLine> b)
    {
        b.ToTable("ar_invoice_lines", t => t.HasCheckConstraint("ck_ar_invoice_lines_amounts", "quantity > 0 AND unit_price >= 0 AND net >= 0 AND tax >= 0"));
        b.Property(x => x.Id).ValueGeneratedNever(); // ids made in code: lines added to a saved parent are inserts
        b.HasKey(x => x.Id);
        b.Property(x => x.Description).HasMaxLength(200).IsRequired();
        b.Property(x => x.IncomeAccountCode).HasMaxLength(20).IsRequired();
        b.Property(x => x.Quantity).HasPrecision(19, 4);
        b.Property(x => x.UnitPrice).HasPrecision(19, 4);
        b.Property(x => x.TaxCode).HasMaxLength(TaxCode.CodeMaxLength);
        b.Property(x => x.Net).HasPrecision(19, 4);
        b.Property(x => x.Tax).HasPrecision(19, 4);
        b.HasIndex(x => new { x.ArInvoiceId, x.LineNo }).IsUnique();
    }
}

internal sealed class ArReceiptConfiguration : IEntityTypeConfiguration<ArReceipt>
{
    public void Configure(EntityTypeBuilder<ArReceipt> b)
    {
        b.ToTable("ar_receipts", t => t.HasCheckConstraint("ck_ar_receipts_amount", "amount > 0"));
        b.HasKey(x => x.Id);
        b.Property(x => x.Number).HasMaxLength(20).IsRequired();
        b.Property(x => x.CustomerCode).HasMaxLength(Customer.CodeMaxLength).IsRequired();
        b.Property(x => x.CurrencyCode).HasMaxLength(3).IsRequired();
        b.Property(x => x.Amount).HasPrecision(19, 4);
        b.Property(x => x.BankAccountCode).HasMaxLength(20).IsRequired();
        b.Property(x => x.Reference).HasMaxLength(50);
        b.Property(x => x.ExchangeRate).HasPrecision(18, Domain.ExchangeRate.RateDecimals);
        b.Ignore(x => x.Unallocated);
        b.Ignore(x => x.Available);
        b.Property(x => x.CreditUsed).HasPrecision(19, 4);
        b.Ignore(x => x.IsPosted);
        b.HasIndex(x => x.Number).IsUnique();
        b.HasIndex(x => new { x.CustomerId, x.ReceiptDate });
        b.HasOne<Customer>().WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.Allocations).WithOne().HasForeignKey(a => a.ArReceiptId).OnDelete(DeleteBehavior.Cascade);
        b.Navigation(x => x.Allocations).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class ArReceiptAllocationConfiguration : IEntityTypeConfiguration<ArReceiptAllocation>
{
    public void Configure(EntityTypeBuilder<ArReceiptAllocation> b)
    {
        b.ToTable("ar_receipt_allocations", t => t.HasCheckConstraint("ck_ar_receipt_allocations_amount", "amount > 0"));
        b.Property(x => x.Id).ValueGeneratedNever(); // ids made in code: new rows on a tracked parent are inserts
        b.HasKey(x => x.Id);
        b.Property(x => x.Amount).HasPrecision(19, 4);
        b.HasIndex(x => new { x.ArReceiptId, x.ArInvoiceId }).IsUnique();
        b.HasIndex(x => x.ArInvoiceId);
        b.HasOne<ArInvoice>().WithMany().HasForeignKey(x => x.ArInvoiceId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class SupplierConfiguration : IEntityTypeConfiguration<Supplier>
{
    public void Configure(EntityTypeBuilder<Supplier> b)
    {
        b.ToTable("suppliers", t => t.HasCheckConstraint("ck_suppliers_terms", "payment_terms_days BETWEEN 0 AND 365"));
        b.HasKey(x => x.Id);
        b.Property(x => x.Code).HasMaxLength(Supplier.CodeMaxLength).IsRequired();
        b.Property(x => x.Name).HasMaxLength(200).IsRequired();
        b.Property(x => x.CurrencyCode).HasMaxLength(3).IsRequired();
        b.Property(x => x.PayableAccountCode).HasMaxLength(20).IsRequired();
        b.Property(x => x.TaxNumber).HasMaxLength(30);
        b.Property(x => x.Email).HasMaxLength(200);
        b.HasIndex(x => x.Code).IsUnique();
        b.HasOne<Currency>().WithMany().HasForeignKey(x => x.CurrencyCode).HasPrincipalKey(c => c.Code).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ApBillConfiguration : IEntityTypeConfiguration<ApBill>
{
    public void Configure(EntityTypeBuilder<ApBill> b)
    {
        // Posted-bill and no-delete triggers are hand-written SQL (db/postgres/migrations/ledger/013_payables_guards.sql).
        b.ToTable("ap_bills", t =>
        {
            t.HasCheckConstraint("ck_ap_bills_totals", "gross_total = net_total + tax_total AND gross_total > 0");
            t.HasCheckConstraint("ck_ap_bills_paid", "amount_paid >= 0 AND amount_paid <= gross_total");
            t.HasCheckConstraint("ck_ap_bills_credited", "amount_credited >= 0 AND amount_credited <= gross_total");
            t.HasCheckConstraint("ck_ap_bills_due", "due_date >= bill_date");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Number).HasMaxLength(20).IsRequired();
        b.Property(x => x.SupplierInvoiceNumber).HasMaxLength(50).IsRequired();
        b.Property(x => x.SupplierCode).HasMaxLength(Supplier.CodeMaxLength).IsRequired();
        b.Property(x => x.CurrencyCode).HasMaxLength(3).IsRequired();
        b.Property(x => x.Reference).HasMaxLength(50);
        b.Property(x => x.Description).HasMaxLength(200).IsRequired();
        b.Property(x => x.NetTotal).HasPrecision(19, 4);
        b.Property(x => x.TaxTotal).HasPrecision(19, 4);
        b.Property(x => x.GrossTotal).HasPrecision(19, 4);
        b.Property(x => x.AmountPaid).HasPrecision(19, 4);
        b.Property(x => x.AmountCredited).HasPrecision(19, 4);
        b.Property(x => x.ExchangeRate).HasPrecision(18, Domain.ExchangeRate.RateDecimals);
        b.Ignore(x => x.Outstanding);
        b.Ignore(x => x.IsPosted);
        b.HasIndex(x => x.Number).IsUnique();
        b.HasIndex(x => new { x.SupplierId, x.BillDate });
        b.HasIndex(x => new { x.SupplierId, x.SupplierInvoiceNumber }).IsUnique();
        b.HasOne<Supplier>().WithMany().HasForeignKey(x => x.SupplierId).OnDelete(DeleteBehavior.Restrict);
        b.Property(x => x.SourceModule).HasMaxLength(20);
        b.HasMany(x => x.Lines).WithOne().HasForeignKey(l => l.ApBillId).OnDelete(DeleteBehavior.Cascade);
        b.Navigation(x => x.Lines).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class ApBillLineConfiguration : IEntityTypeConfiguration<ApBillLine>
{
    public void Configure(EntityTypeBuilder<ApBillLine> b)
    {
        b.ToTable("ap_bill_lines", t => t.HasCheckConstraint("ck_ap_bill_lines_amounts", "quantity > 0 AND unit_price >= 0 AND net >= 0 AND tax >= 0 AND base_net >= 0"));
        b.Property(x => x.Id).ValueGeneratedNever(); // ids made in code: lines added to a saved parent are inserts
        b.HasKey(x => x.Id);
        b.Property(x => x.Description).HasMaxLength(200).IsRequired();
        b.Property(x => x.ExpenseAccountCode).HasMaxLength(20).IsRequired();
        b.Property(x => x.Quantity).HasPrecision(19, 4);
        b.Property(x => x.UnitPrice).HasPrecision(19, 4);
        b.Property(x => x.TaxCode).HasMaxLength(TaxCode.CodeMaxLength);
        b.Property(x => x.Net).HasPrecision(19, 4);
        b.Property(x => x.Tax).HasPrecision(19, 4);
        b.Property(x => x.BaseNet).HasPrecision(19, 4);
        b.HasIndex(x => new { x.ApBillId, x.LineNo }).IsUnique();
    }
}

internal sealed class ApPaymentConfiguration : IEntityTypeConfiguration<ApPayment>
{
    public void Configure(EntityTypeBuilder<ApPayment> b)
    {
        b.ToTable("ap_payments", t => t.HasCheckConstraint("ck_ap_payments_amount", "amount > 0"));
        b.HasKey(x => x.Id);
        b.Property(x => x.Number).HasMaxLength(20).IsRequired();
        b.Property(x => x.SupplierCode).HasMaxLength(Supplier.CodeMaxLength).IsRequired();
        b.Property(x => x.CurrencyCode).HasMaxLength(3).IsRequired();
        b.Property(x => x.Amount).HasPrecision(19, 4);
        b.Property(x => x.BankAccountCode).HasMaxLength(20).IsRequired();
        b.Property(x => x.Reference).HasMaxLength(50);
        b.Property(x => x.ExchangeRate).HasPrecision(18, Domain.ExchangeRate.RateDecimals);
        b.Ignore(x => x.Unallocated);
        b.Ignore(x => x.Available);
        b.Property(x => x.CreditUsed).HasPrecision(19, 4);
        b.Ignore(x => x.IsPosted);
        b.HasIndex(x => x.Number).IsUnique();
        b.HasIndex(x => new { x.SupplierId, x.PaymentDate });
        b.HasOne<Supplier>().WithMany().HasForeignKey(x => x.SupplierId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.Allocations).WithOne().HasForeignKey(a => a.ApPaymentId).OnDelete(DeleteBehavior.Cascade);
        b.Navigation(x => x.Allocations).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class ApPaymentAllocationConfiguration : IEntityTypeConfiguration<ApPaymentAllocation>
{
    public void Configure(EntityTypeBuilder<ApPaymentAllocation> b)
    {
        b.ToTable("ap_payment_allocations", t => t.HasCheckConstraint("ck_ap_payment_allocations_amount", "amount > 0"));
        b.Property(x => x.Id).ValueGeneratedNever(); // ids made in code: new rows on a tracked parent are inserts
        b.HasKey(x => x.Id);
        b.Property(x => x.Amount).HasPrecision(19, 4);
        b.HasIndex(x => new { x.ApPaymentId, x.ApBillId }).IsUnique();
        b.HasIndex(x => x.ApBillId);
        b.HasOne<ApBill>().WithMany().HasForeignKey(x => x.ApBillId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class BankAccountConfiguration : IEntityTypeConfiguration<BankAccount>
{
    public void Configure(EntityTypeBuilder<BankAccount> b)
    {
        // Fixed-terms and no-delete triggers are hand-written SQL (db/postgres/migrations/ledger/015_cash_bank_guards.sql).
        b.ToTable("bank_accounts", t => t.HasCheckConstraint("ck_bank_accounts_last4", "account_number_last4 IS NULL OR account_number_last4 ~ '^[0-9]{4}$'"));
        b.HasKey(x => x.Id);
        b.Property(x => x.Code).HasMaxLength(BankAccount.CodeMaxLength).IsRequired();
        b.Property(x => x.Name).HasMaxLength(100).IsRequired();
        b.Property(x => x.BankName).HasMaxLength(100);
        b.Property(x => x.AccountNumberLast4).HasMaxLength(4);
        b.Property(x => x.CurrencyCode).HasMaxLength(3).IsRequired();
        b.Property(x => x.GlAccountCode).HasMaxLength(20).IsRequired();
        b.HasIndex(x => x.Code).IsUnique();
        b.HasIndex(x => x.GlAccountCode).IsUnique();
        b.HasOne<Currency>().WithMany().HasForeignKey(x => x.CurrencyCode).HasPrincipalKey(c => c.Code).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class BankEntryConfiguration : IEntityTypeConfiguration<BankEntry>
{
    public void Configure(EntityTypeBuilder<BankEntry> b)
    {
        b.ToTable("bank_entries", t =>
        {
            t.HasCheckConstraint("ck_bank_entries_amount", "amount > 0");
            t.HasCheckConstraint("ck_bank_entries_kind", "kind IN ('Receipt','Payment','Transfer') AND (kind = 'Transfer') = (to_bank_account_code IS NOT NULL)");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Number).HasMaxLength(20).IsRequired();
        b.Property(x => x.BankAccountCode).HasMaxLength(BankAccount.CodeMaxLength).IsRequired();
        b.Property(x => x.Kind).HasConversion<string>().HasMaxLength(10);
        b.Property(x => x.Amount).HasPrecision(19, 4);
        b.Property(x => x.CounterAccountCode).HasMaxLength(20).IsRequired();
        b.Property(x => x.ToBankAccountCode).HasMaxLength(BankAccount.CodeMaxLength);
        b.Property(x => x.Description).HasMaxLength(200).IsRequired();
        b.Property(x => x.Reference).HasMaxLength(50);
        b.Ignore(x => x.IsPosted);
        b.HasIndex(x => x.Number).IsUnique();
        b.HasIndex(x => new { x.BankAccountId, x.EntryDate });
        b.HasOne<BankAccount>().WithMany().HasForeignKey(x => x.BankAccountId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class BankStatementLineConfiguration : IEntityTypeConfiguration<BankStatementLine>
{
    public void Configure(EntityTypeBuilder<BankStatementLine> b)
    {
        b.ToTable("bank_statement_lines", t => t.HasCheckConstraint("ck_bank_statement_lines_amount", "amount <> 0"));
        b.HasKey(x => x.Id);
        b.Property(x => x.Description).HasMaxLength(200).IsRequired();
        b.Property(x => x.Reference).HasMaxLength(50);
        b.Property(x => x.Amount).HasPrecision(19, 4);
        b.Ignore(x => x.IsMatched);
        b.HasIndex(x => new { x.BankAccountId, x.LineDate });
        b.HasIndex(x => x.MatchedJournalLineId).IsUnique().HasFilter("matched_journal_line_id IS NOT NULL");
        b.HasOne<BankAccount>().WithMany().HasForeignKey(x => x.BankAccountId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<JournalLine>().WithMany().HasForeignKey(x => x.MatchedJournalLineId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class BudgetConfiguration : IEntityTypeConfiguration<Budget>
{
    public void Configure(EntityTypeBuilder<Budget> b)
    {
        b.ToTable("budgets", t => t.HasCheckConstraint("ck_budgets_period", "months BETWEEN 1 AND 24 AND EXTRACT(DAY FROM start_month) = 1"));
        b.HasKey(x => x.Id);
        b.Property(x => x.Code).HasMaxLength(Budget.CodeMaxLength).IsRequired();
        b.Property(x => x.Name).HasMaxLength(200).IsRequired();
        b.Ignore(x => x.EndDate);
        b.HasIndex(x => x.Code).IsUnique();
        b.HasMany(x => x.Lines).WithOne().HasForeignKey(l => l.BudgetId).OnDelete(DeleteBehavior.Cascade);
        b.Navigation(x => x.Lines).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class BudgetLineConfiguration : IEntityTypeConfiguration<BudgetLine>
{
    public void Configure(EntityTypeBuilder<BudgetLine> b)
    {
        b.ToTable("budget_lines", t => t.HasCheckConstraint("ck_budget_lines_values", "month_index BETWEEN 0 AND 23 AND amount >= 0"));
        b.Property(x => x.Id).ValueGeneratedNever(); // ids made in code: lines added to a saved parent are inserts
        b.HasKey(x => x.Id);
        b.Property(x => x.AccountCode).HasMaxLength(20).IsRequired();
        b.Property(x => x.Amount).HasPrecision(19, 4);
        b.HasIndex(x => new { x.BudgetId, x.AccountCode, x.MonthIndex }).IsUnique();
    }
}
