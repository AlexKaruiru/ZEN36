using Zen36.Modules.Ledger.Domain;
using Zen36.SharedKernel.Auditing;

namespace Zen36.UnitTests.Ledger;

public sealed class ReceivablesTests
{
    private static readonly DateOnly Day = new(2026, 12, 1);

    private static Customer Acme(int terms = 30, decimal? limit = null) =>
        Customer.Create(" acme ", "Acme Ltd", "kes", "1100", terms, limit, null).Value;

    private static InvoiceLineSpec Line(decimal net, decimal tax = 0, string account = "4000") =>
        new("Consulting", account, 1, net, tax == 0 ? null : "VAT16", net, tax);

    private static ArInvoice PostedInvoice(decimal net, decimal tax = 0, decimal rate = 1m)
    {
        var invoice = ArInvoice.Create("INV-000001", Acme(), Day, null, "Work", [Line(net, tax)]).Value;
        invoice.AutoApprove("maker", "test", DateTimeOffset.UnixEpoch);
        Assert.True(invoice.MarkPosted(Guid.CreateVersion7(), rate, null).IsSuccess);
        return invoice;
    }

    [Fact]
    public void Customer_is_normalized_and_validated()
    {
        var acme = Acme();

        Assert.Equal("ACME", acme.Code);
        Assert.Equal("KES", acme.CurrencyCode);
        Assert.True(acme.IsActive);
        Assert.Equal(LedgerErrors.CustomerSetupInvalid, Customer.Create("X", "x", "KES", "1100", 400, null, null).Error);
        Assert.Equal(LedgerErrors.CustomerSetupInvalid, Customer.Create("X", "x", "KES", "1100", 30, -1m, null).Error);
        Assert.Equal(LedgerErrors.CustomerNameRequired, Customer.Create("X", " ", "KES", "1100", 30, null, null).Error);
    }

    [Fact]
    public void Invoice_totals_and_due_date_from_terms()
    {
        var invoice = ArInvoice.Create("INV-000001", Acme(terms: 30), Day, " PO-9 ", "Work", [Line(100, 16), Line(50)]).Value;

        Assert.Equal(150m, invoice.NetTotal);
        Assert.Equal(16m, invoice.TaxTotal);
        Assert.Equal(166m, invoice.GrossTotal);
        Assert.Equal(166m, invoice.Outstanding);
        Assert.Equal(new DateOnly(2026, 12, 31), invoice.DueDate);
        Assert.Equal("PO-9", invoice.Reference);
        Assert.Equal([1, 2], invoice.Lines.Select(l => l.LineNo));
        Assert.Equal(ApprovalStatus.Pending, invoice.Status);
        Assert.False(invoice.IsPosted);
    }

    [Fact]
    public void Invoice_rules()
    {
        var inactive = Acme();
        inactive.Deactivate();

        Assert.Equal("ledger.customer_inactive", ArInvoice.Create("I", inactive, Day, null, "x", [Line(1)]).Error.Code);
        Assert.Equal(LedgerErrors.InvoiceNeedsLines, ArInvoice.Create("I", Acme(), Day, null, "x", []).Error);
        Assert.Equal(LedgerErrors.InvoiceZero, ArInvoice.Create("I", Acme(), Day, null, "x", [Line(0)]).Error);
        Assert.Equal(LedgerErrors.InvoiceLineInvalid(1), ArInvoice.Create("I", Acme(), Day, null, "x", [Line(10, account: " ")]).Error);
    }

    [Fact]
    public void Only_an_approved_unposted_invoice_posts_and_only_posted_invoices_take_payments()
    {
        var invoice = ArInvoice.Create("INV-000001", Acme(), Day, null, "Work", [Line(100)]).Value;

        Assert.Equal("ledger.invoice_not_postable", invoice.MarkPosted(Guid.CreateVersion7(), 1, null).Error.Code);
        Assert.Equal("ledger.invoice_not_posted", invoice.ApplyPayment(10).Error.Code);

        invoice.AutoApprove("maker", "test", DateTimeOffset.UnixEpoch);
        Assert.True(invoice.MarkPosted(Guid.CreateVersion7(), 1, null).IsSuccess);
        Assert.Equal("ledger.invoice_not_postable", invoice.MarkPosted(Guid.CreateVersion7(), 1, null).Error.Code);
    }

    [Fact]
    public void Payments_reduce_outstanding_but_never_below_zero()
    {
        var invoice = PostedInvoice(100, 16);

        Assert.True(invoice.ApplyPayment(100).IsSuccess);
        Assert.Equal(16m, invoice.Outstanding);
        Assert.Equal("ledger.allocation_too_large", invoice.ApplyPayment(16.01m).Error.Code);
        Assert.True(invoice.ApplyPayment(16).IsSuccess);
        Assert.Equal(0m, invoice.Outstanding);
    }

    [Fact]
    public void Receipt_rules()
    {
        var id = Guid.CreateVersion7();

        Assert.Equal("ledger.currency_amount_invalid", ArReceipt.Create("R", Acme(), Day, 10.001m, 2, "1000", null, []).Error.Code);
        Assert.Equal(LedgerErrors.ReceiptBankRequired, ArReceipt.Create("R", Acme(), Day, 10, 2, " ", null, []).Error);
        Assert.Equal(LedgerErrors.AllocationsExceedReceipt, ArReceipt.Create("R", Acme(), Day, 10, 2, "1000", null, [new(id, 11)]).Error);
        Assert.Equal(LedgerErrors.AllocationsInvalid, ArReceipt.Create("R", Acme(), Day, 10, 2, "1000", null, [new(id, 4), new(id, 5)]).Error);
        Assert.Equal(LedgerErrors.AllocationsInvalid, ArReceipt.Create("R", Acme(), Day, 10, 2, "1000", null, [new(id, 0)]).Error);
    }

    [Fact]
    public void Receipt_keeps_unallocated_as_credit()
    {
        var receipt = ArReceipt.Create("RCT-000001", Acme(), Day, 100, 2, "1000", null, [new(Guid.CreateVersion7(), 60)]).Value;

        Assert.Equal(40m, receipt.Unallocated);
        Assert.Equal("KES", receipt.CurrencyCode);
        Assert.Equal(ApprovalStatus.Pending, receipt.Status);
    }

    [Fact]
    public void Same_rate_receipt_has_no_fx_difference()
    {
        var kes = Currency.Create("KES", "Shilling", 2, true).Value;

        var split = SettlementPosting.Split(100, 1m, [new(60, 1m)], kes);

        Assert.Equal(new SettlementPosting.Result(100, 100, 0), split);
    }

    [Fact]
    public void Foreign_receipt_clears_invoice_at_its_rate_and_books_realised_fx()
    {
        var kes = Currency.Create("KES", "Shilling", 2, true).Value;

        // USD 100 invoiced at 129.50, received at 130.00: bank 13000, receivable cleared 12950, gain 50.
        Assert.Equal(new SettlementPosting.Result(13000, 12950, 50), SettlementPosting.Split(100, 130m, [new(100, 129.5m)], kes));

        // Received at 128: loss of 150 (negative gain). Unallocated USD 20 clears at today's rate.
        Assert.Equal(new SettlementPosting.Result(15360, 15510, -150), SettlementPosting.Split(120, 128m, [new(100, 129.5m)], kes));
    }
}
