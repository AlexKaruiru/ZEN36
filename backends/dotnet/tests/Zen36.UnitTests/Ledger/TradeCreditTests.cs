using Zen36.Modules.Ledger.Domain;
using Zen36.SharedKernel.Auditing;

namespace Zen36.UnitTests.Ledger;

public sealed class TradeCreditTests
{
    private static readonly DateOnly Day = new(2026, 12, 1);
    private static readonly Customer Acme = Customer.Create("ACME", "Acme Ltd", "KES", "1100", 30, null, null).Value;

    private static ArInvoice Invoice(decimal net, bool posted = true)
    {
        var invoice = ArInvoice.Create("INV-000001", Acme, Day, null, "Work", [new("Work", "4000", 1, net, null, net, 0)]).Value;
        if (posted)
        {
            invoice.AutoApprove("maker", "test", DateTimeOffset.UnixEpoch);
            Assert.True(invoice.MarkPosted(Guid.CreateVersion7(), 1, null).IsSuccess);
        }

        return invoice;
    }

    private static TradeNoteSpec Spec(decimal net, IOpenDocument? document = null, DateOnly? date = null, Guid? party = null) =>
        new(party ?? Acme.Id, "ACME", "KES", date ?? Day, document, null, "Returned", [new("Work", "4000", 1, net, null, net, 0)]);

    private static TradeNote PostedNote(decimal net, IOpenDocument? document = null)
    {
        var note = TradeNote.Create(TradeSide.Receivable, "CN-000001", Spec(net, document)).Value;
        note.AutoApprove("maker", "test", DateTimeOffset.UnixEpoch);
        Assert.True(note.MarkPosted(Guid.CreateVersion7(), 1, null).IsSuccess);
        return note;
    }

    [Fact]
    public void A_note_must_fit_the_invoice_it_is_for()
    {
        var invoice = Invoice(100);

        Assert.Equal("ledger.note_too_large", TradeNote.Create(TradeSide.Receivable, "N", Spec(100.01m, invoice)).Error.Code);
        Assert.Equal("ledger.date_before", TradeNote.Create(TradeSide.Receivable, "N", Spec(10, invoice, Day.AddDays(-1))).Error.Code);
        Assert.Equal("ledger.document_of_another_party", TradeNote.Create(TradeSide.Receivable, "N", Spec(10, invoice, party: Guid.CreateVersion7())).Error.Code);
        Assert.Equal("ledger.document_not_posted", TradeNote.Create(TradeSide.Receivable, "N", Spec(10, Invoice(100, posted: false))).Error.Code);
        Assert.Equal(LedgerErrors.NoteZero, TradeNote.Create(TradeSide.Receivable, "N", Spec(0)).Error);

        var note = TradeNote.Create(TradeSide.Receivable, "N", Spec(100, invoice)).Value;
        Assert.IsType<ArCreditNote>(note);
        Assert.Equal((invoice.Id, "INV-000001", 0m), (note.DocumentId, note.DocumentNumber, note.Available)); // nothing to use before it posts
    }

    [Fact]
    public void A_note_settles_what_is_owed_and_leaves_the_rest_as_credit()
    {
        var invoice = Invoice(100);
        Assert.True(invoice.ApplyPayment(70).IsSuccess);
        var note = PostedNote(50, invoice);

        var settles = note.SettleDocument(invoice).Value;

        Assert.Equal((30m, 0m, 50m), (settles, invoice.Outstanding, invoice.AmountCredited));
        Assert.True(note.UseCredit(settles).IsSuccess);
        Assert.Equal(20m, note.Available);
        Assert.Equal("ledger.credit_too_small", note.UseCredit(20.01m).Error.Code);
        // All that is left to credit is 50, however much was paid.
        Assert.Equal("ledger.note_too_large", TradeNote.Create(TradeSide.Receivable, "N", Spec(51, invoice)).Error.Code);
    }

    [Fact]
    public void A_receipt_gives_only_what_was_left_over()
    {
        var receipt = ArReceipt.Create("RCT-000001", Acme, Day, 100, 2, "1010", null, [new(Guid.CreateVersion7(), 60)]).Value;
        Assert.Equal("ledger.credit_too_small", receipt.UseCredit(1).Error.Code); // not posted
        receipt.AutoApprove("maker", "test", DateTimeOffset.UnixEpoch);
        receipt.MarkPosted(Guid.CreateVersion7(), 1, null);

        Assert.True(receipt.UseCredit(25).IsSuccess);
        Assert.Equal((15m, 15m), (receipt.Available, receipt.Unallocated));
        Assert.Equal("ledger.credit_too_small", receipt.UseCredit(16).Error.Code);
    }

    [Fact]
    public void A_refund_is_at_most_what_is_left()
    {
        var note = PostedNote(50);

        Assert.Equal("ledger.credit_too_small", TradeRefund.Create(TradeSide.Receivable, "R", note, Day, 51, 2, "1010", null).Error.Code);
        Assert.Equal("ledger.date_before", TradeRefund.Create(TradeSide.Receivable, "R", note, Day.AddDays(-1), 5, 2, "1010", null).Error.Code);
        Assert.Equal("ledger.currency_amount_invalid", TradeRefund.Create(TradeSide.Receivable, "R", note, Day, 5.001m, 2, "1010", null).Error.Code);
        var refund = TradeRefund.Create(TradeSide.Receivable, "R", note, Day, 50, 2, "1010", " EFT ").Value;
        Assert.Equal((CreditKind.Note, note.Id, "EFT", ApprovalStatus.Pending), (refund.SourceKind, refund.SourceId, refund.Reference, refund.Status));
    }
}
