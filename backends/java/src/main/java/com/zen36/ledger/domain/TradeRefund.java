package com.zen36.ledger.domain;

import com.zen36.infrastructure.auditing.AuditNamed;
import com.zen36.infrastructure.auditing.ApprovableEntity;
import jakarta.persistence.Column;
import jakarta.persistence.Entity;
import jakarta.persistence.EnumType;
import jakarta.persistence.Enumerated;
import jakarta.persistence.Table;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.UUID;
import org.hibernate.annotations.SQLRestriction;

/**
 * Leftover credit paid out: money back to a customer, or money back from a supplier. One receipt, payment or note at a time.
 * Maker-checker; when it posts, the credit must still be there.
 */
@Entity
@Table(name = "trade_refunds", schema = "ledger")
@SQLRestriction("is_deleted = false")
public class TradeRefund extends ApprovableEntity implements AuditNamed {

    @Enumerated(EnumType.STRING)
    @Column(name = "side", nullable = false, length = 10)
    private TradeSide side;

    @Column(name = "number", nullable = false, length = 20)
    private String number;

    @Column(name = "party_code", nullable = false, length = 20)
    private String partyCode;

    @Column(name = "date", nullable = false)
    private LocalDate date;

    @Column(name = "currency_code", nullable = false, length = 3)
    private String currencyCode;

    @Column(name = "amount", nullable = false, precision = 19, scale = 4)
    private BigDecimal amount;

    @Column(name = "bank_account_code", nullable = false, length = 20)
    private String bankAccountCode;

    @Column(name = "reference", length = 50)
    private String reference;

    @Column(name = "ar_receipt_id")
    private UUID arReceiptId;

    @Column(name = "ap_payment_id")
    private UUID apPaymentId;

    @Column(name = "trade_note_id")
    private UUID tradeNoteId;

    /** Of the receipt, payment or note the credit comes from. */
    @Column(name = "source_number", nullable = false, length = 20)
    private String sourceNumber;

    @Column(name = "exchange_rate", precision = 18, scale = 8)
    private BigDecimal exchangeRate;

    @Column(name = "rate_date")
    private LocalDate rateDate;

    @Column(name = "journal_id")
    private UUID journalId;

    protected TradeRefund() { }

    /** Two classes in .NET, and so two names in the audit log. */
    public static String auditName(TradeSide side) { return side == TradeSide.Receivable ? "ArRefund" : "ApRefund"; }

    @Override
    public String auditName() { return auditName(side); }

    public static String recordType(TradeSide side) { return side == TradeSide.Receivable ? "fin.ar_refund" : "fin.ap_refund"; }

    public static TradeRefund create(TradeSide side, String number, CreditSource source, LocalDate date, BigDecimal amount, int currencyDecimals,
                                     String bankAccountCode, String reference) {
        if (amount.signum() <= 0 || !Rules.fits(amount, currencyDecimals)) {
            throw LedgerErrors.currencyAmountInvalid(source.getCurrencyCode(), currencyDecimals).toException();
        }
        source.checkCredit(amount);
        if (date.isBefore(source.date())) {
            throw LedgerErrors.dateBefore(source.getNumber(), source.date()).toException();
        }
        var note = source.kind() == CreditSource.Kind.Note;
        var refund = new TradeRefund();
        refund.side = side;
        refund.number = number;
        refund.partyCode = source.partyCode();
        refund.date = date;
        refund.currencyCode = source.getCurrencyCode();
        refund.amount = amount;
        refund.bankAccountCode = bankAccountCode.trim();
        refund.reference = Rules.clean(reference);
        refund.tradeNoteId = note ? source.getId() : null;
        refund.arReceiptId = !note && side == TradeSide.Receivable ? source.getId() : null;
        refund.apPaymentId = !note && side == TradeSide.Payable ? source.getId() : null;
        refund.sourceNumber = source.getNumber();
        return refund;
    }

    /** Takes over everything but the number from a freshly checked copy, while this one still waits for approval. */
    public void correct(TradeRefund copy) {
        checkCanCorrect();
        partyCode = copy.partyCode;
        date = copy.date;
        currencyCode = copy.currencyCode;
        amount = copy.amount;
        bankAccountCode = copy.bankAccountCode;
        reference = copy.reference;
        arReceiptId = copy.arReceiptId;
        apPaymentId = copy.apPaymentId;
        tradeNoteId = copy.tradeNoteId;
        sourceNumber = copy.sourceNumber;
        markEdited();
    }

    public void markPosted(UUID journal, BigDecimal rate, LocalDate dateOfRate) {
        if (!isApproved() || journalId != null) {
            throw LedgerErrors.notPostable(number).toException();
        }
        journalId = journal;
        exchangeRate = rate;
        rateDate = dateOfRate;
    }

    public CreditSource.Kind sourceKind() { return tradeNoteId == null ? CreditSource.Kind.Settlement : CreditSource.Kind.Note; }

    public UUID sourceId() { return tradeNoteId != null ? tradeNoteId : arReceiptId != null ? arReceiptId : apPaymentId; }

    public TradeSide getSide() { return side; }
    public String getNumber() { return number; }
    public String getPartyCode() { return partyCode; }
    public LocalDate getDate() { return date; }
    public String getCurrencyCode() { return currencyCode; }
    public BigDecimal getAmount() { return amount; }
    public String getBankAccountCode() { return bankAccountCode; }
    public String getReference() { return reference; }
    public String getSourceNumber() { return sourceNumber; }
    public BigDecimal getExchangeRate() { return exchangeRate; }
    public LocalDate getRateDate() { return rateDate; }
    public UUID getJournalId() { return journalId; }
}
