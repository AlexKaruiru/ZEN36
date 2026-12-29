using Microsoft.EntityFrameworkCore;
using Zen36.Infrastructure.Common.Persistence;
using Zen36.Modules.Ledger.Domain;

namespace Zen36.Modules.Ledger.Infrastructure;

public sealed class LedgerDbContext(DbContextOptions<LedgerDbContext> options) : ModuleDbContext(options)
{
    public const string SchemaName = "ledger";

    public DbSet<Account> Accounts => Set<Account>();

    public DbSet<JournalEntry> JournalEntries => Set<JournalEntry>();

    public DbSet<FiscalPeriod> FiscalPeriods => Set<FiscalPeriod>();

    public DbSet<PostingRule> PostingRules => Set<PostingRule>();

    public DbSet<TaxCode> TaxCodes => Set<TaxCode>();

    public DbSet<Currency> Currencies => Set<Currency>();

    public DbSet<ExchangeRate> ExchangeRates => Set<ExchangeRate>();

    public DbSet<Customer> Customers => Set<Customer>();

    public DbSet<ArInvoice> ArInvoices => Set<ArInvoice>();

    public DbSet<ArReceipt> ArReceipts => Set<ArReceipt>();

    public DbSet<Supplier> Suppliers => Set<Supplier>();

    public DbSet<ApBill> ApBills => Set<ApBill>();

    public DbSet<ApPayment> ApPayments => Set<ApPayment>();

    public DbSet<TradeNote> TradeNotes => Set<TradeNote>();

    public DbSet<TradeRefund> TradeRefunds => Set<TradeRefund>();

    public DbSet<CreditUse> CreditUses => Set<CreditUse>();

    public DbSet<BankAccount> BankAccounts => Set<BankAccount>();

    public DbSet<BankEntry> BankEntries => Set<BankEntry>();

    public DbSet<BankStatementLine> BankStatementLines => Set<BankStatementLine>();

    public DbSet<Budget> Budgets => Set<Budget>();

    internal DbSet<DocumentCounter> DocumentCounters => Set<DocumentCounter>();

    internal DbSet<JournalCounter> JournalCounters => Set<JournalCounter>();

    protected override string Schema => SchemaName;

    protected override void ConfigureModel(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(LedgerDbContext).Assembly);
}

/// <summary>Single-row counter for gap-free journal numbers (row-locked by UPDATE … RETURNING).</summary>
internal sealed class JournalCounter
{
    public int Id { get; set; }

    public long LastNumber { get; set; }
}

/// <summary>Gap-free numbers per document series (ar_invoice, ar_receipt...). Used only through raw SQL.</summary>
internal sealed class DocumentCounter
{
    public string Series { get; set; } = string.Empty;

    public long LastNumber { get; set; }
}
