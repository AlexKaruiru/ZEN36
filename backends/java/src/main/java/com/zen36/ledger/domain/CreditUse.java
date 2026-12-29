package com.zen36.ledger.domain;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.Column;
import jakarta.persistence.Entity;
import jakarta.persistence.EnumType;
import jakarta.persistence.Enumerated;
import jakarta.persistence.Table;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.UUID;

/**
 * One use of credit: for an invoice or bill, or paid out in a refund. Written once, never changed: together they are where a credit
 * went. The part of a receipt used when it was entered is in its allocations instead.
 */
@Entity
@Table(name = "credit_uses", schema = "ledger")
public class CreditUse extends AuditableEntity {

    @Enumerated(EnumType.STRING)
    @Column(name = "side", nullable = false, length = 10)
    private TradeSide side;

    @Column(name = "party_code", nullable = false, length = 20)
    private String partyCode;

    @Column(name = "date", nullable = false)
    private LocalDate date;

    @Column(name = "currency_code", nullable = false, length = 3)
    private String currencyCode;

    @Column(name = "amount", nullable = false, precision = 19, scale = 4)
    private BigDecimal amount;

    @Column(name = "ar_receipt_id")
    private UUID arReceiptId;

    @Column(name = "ap_payment_id")
    private UUID apPaymentId;

    @Column(name = "trade_note_id")
    private UUID tradeNoteId;

    @Column(name = "source_number", nullable = false, length = 20)
    private String sourceNumber;

    @Column(name = "ar_invoice_id")
    private UUID arInvoiceId;

    @Column(name = "ap_bill_id")
    private UUID apBillId;

    @Column(name = "trade_refund_id")
    private UUID tradeRefundId;

    /** Of the invoice, bill or refund it went to. */
    @Column(name = "target_number", nullable = false, length = 20)
    private String targetNumber;

    /** The exchange difference, where the two were posted at different rates. */
    @Column(name = "journal_id")
    private UUID journalId;

    protected CreditUse() { }

    public static CreditUse forDocument(TradeSide side, CreditSource source, OpenDocument document, LocalDate date, BigDecimal amount, UUID journalId) {
        var use = from(side, source, date, amount, journalId);
        use.targetNumber = document.getNumber();
        use.arInvoiceId = side == TradeSide.Receivable ? document.getId() : null;
        use.apBillId = side == TradeSide.Payable ? document.getId() : null;
        return use;
    }

    public static CreditUse forRefund(CreditSource source, TradeRefund refund, UUID journalId) {
        var use = from(refund.getSide(), source, refund.getDate(), refund.getAmount(), journalId);
        use.targetNumber = refund.getNumber();
        use.tradeRefundId = refund.getId();
        return use;
    }

    private static CreditUse from(TradeSide side, CreditSource source, LocalDate date, BigDecimal amount, UUID journalId) {
        var note = source.kind() == CreditSource.Kind.Note;
        var use = new CreditUse();
        use.side = side;
        use.partyCode = source.partyCode();
        use.date = date;
        use.currencyCode = source.getCurrencyCode();
        use.amount = amount;
        use.tradeNoteId = note ? source.getId() : null;
        use.arReceiptId = !note && side == TradeSide.Receivable ? source.getId() : null;
        use.apPaymentId = !note && side == TradeSide.Payable ? source.getId() : null;
        use.sourceNumber = source.getNumber();
        use.journalId = journalId;
        return use;
    }

    public CreditSource.Kind sourceKind() { return tradeNoteId == null ? CreditSource.Kind.Settlement : CreditSource.Kind.Note; }

    public UUID sourceId() { return tradeNoteId != null ? tradeNoteId : arReceiptId != null ? arReceiptId : apPaymentId; }

    public UUID documentId() { return arInvoiceId != null ? arInvoiceId : apBillId; }

    public String getPartyCode() { return partyCode; }
    public LocalDate getDate() { return date; }
    public String getCurrencyCode() { return currencyCode; }
    public BigDecimal getAmount() { return amount; }
    public String getSourceNumber() { return sourceNumber; }
    public UUID getTradeRefundId() { return tradeRefundId; }
    public String getTargetNumber() { return targetNumber; }
    public UUID getJournalId() { return journalId; }
}
