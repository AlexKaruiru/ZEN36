using System.Linq.Expressions;
using Microsoft.Extensions.Options;
using Zen36.Modules.Ledger.Contracts;
using Zen36.Modules.Tax;
using Zen36.Modules.Tax.Application;
using Zen36.Modules.Tax.Domain;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Reporting;

namespace Zen36.UnitTests.Tax;

/// <summary>
/// Tax compliance with in-memory fakes: a ledger register with January and February 2027 sales and purchases, VAT returns
/// with credit brought forward and withholding VAT credits, withholding and manual returns, the calendar, eTIMS and the
/// iTax-shaped schedules. Today is 10 March 2027. SQL guards need PostgreSQL (TEST_LOG).
/// </summary>
public sealed class TaxTests
{
    private readonly Store store = new();
    private readonly Register register = new();
    private readonly Gateway gateway = new();
    private readonly TaxOptions options = new() { Pin = "P000111222Z" };
    private readonly User user = new();

    private static CancellationToken Ct => CancellationToken.None;

    private TaxComplianceService Tax => new(store, store, register, user, new Clock(), Options.Create(options));

    private EtimsService Etims => new(store, store, register, gateway, new Clock(), Options.Create(options));

    private static T Ok<T>(Result<T> result)
    {
        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Message : null);
        return result.Value;
    }

    private static TaxDocumentLine L(string? code, decimal rate, decimal net) => new("Line", code, rate, net, decimal.Round(net * rate / 100, 2));

    private void SeedLedger()
    {
        register.Documents.Add(new(TaxDocumentKind.Purchase, "BILL-0", "S-77", new(2027, 1, 12), "SUP1", "Stationers Ltd", "P052", "KES", "Stock", [L("S", 16, 25_000)]));
        register.Documents.Add(new(TaxDocumentKind.Sale, "INV-1", null, new(2027, 2, 3), "C1", "Acme Ltd", "P051", "KES", "February sales",
            [L("S", 16, 100_000), L("Z", 0, 50_000), L("E", 0, 20_000), L(null, 0, 999)]));
        register.Documents.Add(new(TaxDocumentKind.Purchase, "BILL-1", "X-1", new(2027, 2, 8), "SUP2", "Jua Kali Works", null, "KES", "Repairs", [L("S", 16, 40_000)]));
        register.Documents.Add(new(TaxDocumentKind.Purchase, "BILL-2", "S-90", new(2027, 2, 9), "SUP1", "Stationers Ltd", "P052", "KES", "Stock", [L("S", 16, 10_000)]));
    }

    [Fact]
    public async Task Vat_return_brings_credit_forward_takes_withholding_vat_and_locks_once_filed()
    {
        SeedLedger();
        Assert.Equal(8, (await Tax.AddKenyaDefaultsAsync(Ct)).Count);
        Assert.Equal(8, (await Tax.AddKenyaDefaultsAsync(Ct)).Count); // nothing added twice
        Assert.Equal("tax.period_open", (await Tax.PrepareAsync(new("VAT", 2027, 3), Ct)).Error.Code);

        var jan = Ok(await Tax.PrepareAsync(new("VAT", 2027, 1), Ct));
        Assert.Equal((0m, 4_000m), (jan.Payable, jan.CreditCarriedForward));
        Ok(await Tax.AddCertificateAsync(new(CertificateDirection.Received, WithholdingKind.Vat, "WV-1", new(2027, 2, 15), "P051", "Acme Ltd", "INV-1", 116_000, 2_000), Ct));

        var feb = Ok(await Tax.PrepareAsync(new("VAT", 2027, 2), Ct));
        Assert.Equal(0m, feb.CreditBroughtForward); // January not filed yet
        Assert.Contains(feb.Warnings, w => w.Contains("2027-01"));
        Assert.Contains(feb.Warnings, w => w.Contains("BILL-1"));

        Ok(await Tax.FileAsync("VAT", 2027, 1, new("KRA-ACK-1"), Ct));
        feb = Ok(await Tax.PrepareAsync(new("VAT", 2027, 2), Ct));
        Assert.Equal((100_000m, 50_000m, 20_000m, 16_000m), (feb.TaxableSales, feb.ZeroRatedSales, feb.ExemptSales, feb.OutputTax));
        Assert.Equal((50_000m, 8_000m, 2_000m, 4_000m), (feb.TaxablePurchases, feb.InputTax, feb.WithholdingCredits, feb.CreditBroughtForward));
        Assert.Equal((2_000m, 0m), (feb.Payable, feb.CreditCarriedForward)); // 16,000 - 8,000 - 2,000 - 4,000

        Assert.Equal("tax.return_not_filed", (await Tax.PayAsync("VAT", 2027, 2, new("PRN-1", new(2027, 3, 9)), Ct)).Error.Code);
        Assert.Equal("tax.invalid", (await Tax.FileAsync("VAT", 2027, 2, new(" "), Ct)).Error.Code);
        Ok(await Tax.FileAsync("VAT", 2027, 2, new("KRA-ACK-2"), Ct));
        Assert.Equal("tax.return_filed", (await Tax.PrepareAsync(new("VAT", 2027, 2), Ct)).Error.Code);
        Assert.Equal("tax.return_filed",
            (await Tax.AddCertificateAsync(new(CertificateDirection.Received, WithholdingKind.Vat, "WV-2", new(2027, 2, 20), "P051", "Acme Ltd", null, 11_600, 200), Ct)).Error.Code);
        var paid = Ok(await Tax.PayAsync("VAT", 2027, 2, new("PRN-1", new(2027, 3, 9)), Ct));
        Assert.Equal((ReturnStatus.Paid, "registrar"), (paid.Status, paid.FiledBy));
        Assert.Equal("tax.invalid", (await Tax.PayAsync("VAT", 2027, 2, new("PRN-2", new(2027, 3, 9)), Ct)).Error.Code);
    }

    [Fact]
    public async Task Withholding_and_manual_returns_and_the_filing_calendar()
    {
        await Tax.AddKenyaDefaultsAsync(Ct);
        Assert.Equal("tax.invalid", (await Tax.AddCertificateAsync(new(CertificateDirection.Issued, WithholdingKind.IncomeTax, "WT-1", new(2027, 2, 10), "P052", "Stationers Ltd", null, 100, 200), Ct)).Error.Code);
        Ok(await Tax.AddCertificateAsync(new(CertificateDirection.Issued, WithholdingKind.IncomeTax, "WT-1", new(2027, 2, 10), "P052", "Stationers Ltd", "S-90", 100_000, 5_000), Ct));
        Ok(await Tax.AddCertificateAsync(new(CertificateDirection.Received, WithholdingKind.IncomeTax, "WT-9", new(2027, 2, 11), "P051", "Acme Ltd", "INV-1", 50_000, 2_500), Ct));
        Assert.Equal(5_000m, Ok(await Tax.PrepareAsync(new("WHT", 2027, 2), Ct)).Payable); // only what we withheld
        Assert.Single(await Tax.ListCertificatesAsync(2027, 2, CertificateDirection.Received, Ct));

        Assert.Equal("tax.invalid", (await Tax.PrepareAsync(new("PAYE", 2027, 2), Ct)).Error.Code);
        Assert.Equal(45_000m, Ok(await Tax.PrepareAsync(new("PAYE", 2027, 2, 45_000), Ct)).Payable);
        Assert.Equal("tax.not_found", (await Tax.PrepareAsync(new("XYZ", 2027, 2), Ct)).Error.Code);

        Ok(await Tax.UpdateObligationAsync("TOT", new("Turnover tax", 20, false), Ct));
        var calendar = await Tax.CalendarAsync(2027, Ct);
        Assert.Equal(7 * 12, calendar.Count);
        string Status(string code, int month) => calendar.Single(c => c.ObligationCode == code && c.Period == $"2027-{month:00}").Status;
        Assert.Equal(("Overdue", "Overdue", "Due", "Upcoming"), (Status("PAYE", 2), Status("NSSF", 1), Status("VAT", 2), Status("VAT", 3)));
        Assert.Equal(new DateOnly(2027, 3, 20), calendar.Single(c => c.ObligationCode == "VAT" && c.Period == "2027-02").DueDate);
        Assert.Equal(45_000m, calendar.Single(c => c.ObligationCode == "PAYE" && c.Period == "2027-02").Payable);
    }

    [Fact]
    public async Task Etims_queue_and_send_and_the_vat_schedules()
    {
        SeedLedger();
        Assert.Equal("tax.etims_off", (await Etims.SendAsync(Ct)).Error.Code);
        Assert.Equal((1, 0), Ok(await Etims.QueueAsync(new(new(2027, 2, 1), new(2027, 2, 28)), Ct)) is var q ? (q.Queued, q.AlreadyQueued) : default);
        Assert.Equal((0, 1), Ok(await Etims.QueueAsync(new(new(2027, 1, 1), new(2027, 2, 28)), Ct)) is var q2 ? (q2.Queued, q2.AlreadyQueued) : default);

        gateway.Enabled = true;
        Assert.Equal(1, Ok(await Etims.SendAsync(Ct)).Sent);
        Assert.Equal("P000111222Z", gateway.Sent.Single().SellerPin);
        Assert.Equal(4, gateway.Sent.Single().Lines.Count);
        Assert.Equal(0, Ok(await Etims.SendAsync(Ct)).Sent);

        var gone = new TaxDocument(TaxDocumentKind.Sale, "INV-2", null, new(2027, 2, 20), "C2", "Beta", null, "KES", "Reversed later", [L("S", 16, 1_000)]);
        register.Documents.Add(gone);
        Ok(await Etims.QueueAsync(new(new(2027, 2, 1), new(2027, 2, 28)), Ct));
        register.Documents.Remove(gone);
        var run = Ok(await Etims.SendAsync(Ct));
        Assert.Equal((0, 1), (run.Sent, run.Failed));
        Assert.Contains("no longer posted", run.Errors.Single());
        var sent = Assert.Single(await Etims.ListAsync(EtimsStatus.Sent, null, null, Ct));
        Assert.StartsWith("CU-", sent.ControlNumber);

        var reports = new TaxReportSource(register, store, Tax);
        var sales = Ok(await reports.RunAsync("tax.vat_sales", Args(("year", 2027m), ("month", 2m)), Ct));
        Assert.Equal(3, sales.Rows.Count); // INV-1 by tax code S, Z, E; the untaxed line left out
        Assert.Equal(sent.ControlNumber, sales.Rows[0][2]);
        Assert.Equal(16_000m, sales.Totals![8]);
        var purchases = Ok(await reports.RunAsync("tax.vat_purchases", Args(("year", 2027m), ("month", 2m)), Ct));
        Assert.Equal(["X-1", "S-90"], purchases.Rows.Select(r => (string)r[3]!));
        Assert.Equal(8_000m, purchases.Totals![8]);
    }

    private static ReportArgs Args(params (string Key, object Value)[] values) => new(values.ToDictionary(v => v.Key, v => (object?)v.Value));

    private sealed class Store : ITaxRepository, ITaxUnitOfWork
    {
        private readonly List<Entity> rows = [];

        public Task<List<T>> ListAsync<T>(Expression<Func<T, bool>>? where, CancellationToken cancellationToken)
            where T : Entity
        {
            var test = where?.Compile() ?? (_ => true);
            return Task.FromResult(rows.OfType<T>().Where(test).ToList());
        }

        public void Add<T>(T entity)
            where T : Entity => rows.Add(entity);

        public Task SaveChangesAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public Task<bool> TrySaveChangesAsync(CancellationToken cancellationToken) => Task.FromResult(true);
    }

    private sealed class Register : ITaxRegister
    {
        public List<TaxDocument> Documents { get; } = [];

        public Task<IReadOnlyList<TaxDocument>> ListAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<TaxDocument>>([.. Documents.Where(d => d.Date >= from && d.Date <= to).OrderBy(d => d.Date)]);
    }

    private sealed class Gateway : IEtimsGateway
    {
        public bool Enabled { get; set; }

        public List<EtimsInvoice> Sent { get; } = [];

        public Task<Result<EtimsReceipt>> SendAsync(EtimsInvoice invoice, CancellationToken cancellationToken)
        {
            Sent.Add(invoice);
            return Task.FromResult(Result<EtimsReceipt>.Success(new($"CU-{Sent.Count:0000}", "sig")));
        }
    }

    private sealed class User : ICurrentUser
    {
        public string? UserName => "registrar";

        public bool HasPermission(string permission) => true;
    }

    private sealed class Clock : IClock
    {
        public DateTimeOffset UtcNow => new(2027, 3, 10, 9, 0, 0, TimeSpan.Zero);
    }
}
