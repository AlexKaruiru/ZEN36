using Zen36.Modules.Ledger.Domain;
using Zen36.SharedKernel.Auditing;

namespace Zen36.UnitTests.Ledger;

public sealed class PayablesTests
{
    private static readonly DateOnly Day = new(2026, 12, 1);

    private static Supplier Bolt(int terms = 45) => Supplier.Create(" bolt ", "Bolt Supplies", "kes", "2100", terms, null).Value;

    private static BillLineSpec Line(decimal net, decimal tax = 0) => new("Stationery", "6100", 1, net, tax == 0 ? null : "VAT16", net, tax);

    [Fact]
    public void Supplier_is_normalized_and_validated()
    {
        var bolt = Bolt();

        Assert.Equal("BOLT", bolt.Code);
        Assert.Equal("KES", bolt.CurrencyCode);
        Assert.Equal("2100", bolt.PayableAccountCode);
        Assert.Equal(LedgerErrors.SupplierSetupInvalid, Supplier.Create("X", "x", "KES", "2100", -1, null).Error);
        Assert.Equal(LedgerErrors.SupplierNameRequired, Supplier.Create("X", " ", "KES", "2100", 30, null).Error);
    }

    [Fact]
    public void Bill_keeps_supplier_invoice_number_totals_and_due_date()
    {
        var bill = ApBill.Create("BILL-000001", Bolt(terms: 45), " SI-778 ", Day, null, "December stationery", [Line(100, 16), Line(20)]).Value;

        Assert.Equal("SI-778", bill.SupplierInvoiceNumber);
        Assert.Equal(136m, bill.GrossTotal);
        Assert.Equal(new DateOnly(2027, 1, 15), bill.DueDate);
        Assert.Equal(ApprovalStatus.Pending, bill.Status);
    }

    [Theory]
    [InlineData(" ")]
    [InlineData("123456789012345678901234567890123456789012345678901")]
    public void Supplier_invoice_number_is_required_and_at_most_50(string number) =>
        Assert.Equal(LedgerErrors.SupplierInvoiceNumberRequired, ApBill.Create("B", Bolt(), number, Day, null, "x", [Line(1)]).Error);

    [Fact]
    public void Payment_settles_posted_bills_only_and_keeps_the_rest_as_advance()
    {
        var bill = ApBill.Create("BILL-000001", Bolt(), "SI-1", Day, null, "x", [Line(100)]).Value;
        Assert.Equal("ledger.bill_not_posted", bill.ApplyPayment(10).Error.Code);

        bill.AutoApprove("maker", "test", DateTimeOffset.UnixEpoch);
        bill.MarkPosted(Guid.CreateVersion7(), 1m, null);
        Assert.True(bill.ApplyPayment(100).IsSuccess);
        Assert.Equal(0m, bill.Outstanding);

        var payment = ApPayment.Create("PAY-000001", Bolt(), Day, 150, 2, "1000", null, [new(bill.Id, 100)]).Value;
        Assert.Equal(50m, payment.Unallocated);
    }

    [Fact]
    public void Paying_a_foreign_bill_at_a_higher_rate_is_a_loss()
    {
        var kes = Currency.Create("KES", "Shilling", 2, true).Value;

        // USD 100 billed at 129.50, paid at 130.00: bank 13000 out, payable cleared 12950 -> difference 50 = loss (debit FX).
        var split = SettlementPosting.Split(100, 130m, [new(100, 129.5m)], kes);

        Assert.Equal(new SettlementPosting.Result(13000, 12950, 50), split);
    }
}
