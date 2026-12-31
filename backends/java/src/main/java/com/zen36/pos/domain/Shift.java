package com.zen36.pos.domain;

import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.longer;
import static com.zen36.sharedkernel.Checks.unfit;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.time.OffsetDateTime;
import java.time.ZoneOffset;
import java.util.List;
import java.util.UUID;

/**
 * One cashier's session on a till. Closing counts the cash (cash-up): expected = opening float + cash taken - change given. The shift then posts once to
 * the ledger and issues its stock once, both under its {@link #sourceKey}.
 */
@Entity
@Table(name = "shifts", schema = "pos")
public class Shift extends AuditableEntity {

    @Enumerated(EnumType.STRING)
    @Column(name = "status", nullable = false, length = 20)
    private ShiftStatus status = ShiftStatus.Open;

    @Column(name = "number", nullable = false, length = 20)
    private String number;

    @Column(name = "till_id", nullable = false)
    private UUID tillId;

    @Column(name = "till_code", nullable = false, length = 20)
    private String tillCode;

    @Column(name = "cashier", nullable = false, length = 100)
    private String cashier;

    @Column(name = "opened_at", nullable = false)
    private OffsetDateTime openedAt;

    @Column(name = "opening_float", nullable = false, precision = 19, scale = 4)
    private BigDecimal openingFloat = BigDecimal.ZERO;

    /** Put into the drawer other than by selling, see {@link CashMovement}. */
    @Column(name = "cash_in", nullable = false, precision = 19, scale = 4)
    private BigDecimal cashIn = BigDecimal.ZERO;

    @Column(name = "cash_out", nullable = false, precision = 19, scale = 4)
    private BigDecimal cashOut = BigDecimal.ZERO;

    /** When selling ended: the day it is booked on, also when the drawer is counted the next morning. Null on shifts closed before this was kept. */
    @Column(name = "ended_at")
    private OffsetDateTime endedAt;

    @Column(name = "closed_at")
    private OffsetDateTime closedAt;

    @Column(name = "expected_cash", precision = 19, scale = 4)
    private BigDecimal expectedCash;

    @Column(name = "counted_cash", precision = 19, scale = 4)
    private BigDecimal countedCash;

    @Column(name = "variance", precision = 19, scale = 4)
    private BigDecimal variance;

    @Column(name = "close_note", length = 500)
    private String closeNote;

    @Column(name = "journal_number")
    private Long journalNumber;

    @Column(name = "stock_issue_number", length = 30)
    private String stockIssueNumber;

    /** True once the journal and the stock issue are both done (or there was nothing to post). */
    @Column(name = "posted", nullable = false)
    private boolean posted;

    @Column(name = "posting_error", length = 2000)
    private String postingError;

    protected Shift() { }

    public static Shift open(String number, Till till, String cashier, BigDecimal openingFloat) {
        if (unfit(cashier, 100)) {
            throw PosErrors.TEXT_INVALID.toException();
        }
        if (!PosErrors.isMoney(openingFloat)) {
            throw PosErrors.AMOUNT_INVALID.toException();
        }
        var shift = new Shift();
        shift.number = number;
        shift.tillId = till.getId();
        shift.tillCode = till.getCode();
        shift.cashier = cashier.trim();
        shift.openedAt = OffsetDateTime.now(ZoneOffset.UTC);
        shift.openingFloat = openingFloat;
        return shift;
    }

    public boolean isOf(String userName) { return cashier.equalsIgnoreCase(userName); }

    public boolean isOpen() { return status == ShiftStatus.Open; }

    void checkOpen() {
        if (!isOpen()) {
            throw PosErrors.shiftClosed(number).toException();
        }
    }

    /** A negative amount: taken back. */
    void moveCash(CashDirection direction, BigDecimal amount) {
        checkOpen();
        if (direction == CashDirection.In) {
            cashIn = cashIn.add(amount);
        } else {
            cashOut = cashOut.add(amount);
        }
    }

    /** Frees the till; the drawer is counted later, see {@link #close}. Doing it twice changes nothing. */
    public void endSelling() {
        checkNotClosed();
        status = ShiftStatus.Counting;
        if (endedAt == null) {
            endedAt = OffsetDateTime.now(ZoneOffset.UTC);
        }
    }

    public boolean isClosed() { return status == ShiftStatus.Closed; }

    private void checkNotClosed() {
        if (isClosed()) {
            throw PosErrors.shiftClosed(number).toException();
        }
    }

    public void close(BigDecimal counted, BigDecimal cashTaken, String note) {
        checkNotClosed();
        if (longer(clean(note), 500)) {
            throw PosErrors.TEXT_INVALID.toException();
        }
        if (!PosErrors.isMoney(counted)) {
            throw PosErrors.AMOUNT_INVALID.toException();
        }
        status = ShiftStatus.Closed;
        closedAt = OffsetDateTime.now(ZoneOffset.UTC);
        endedAt = endedAt == null ? closedAt : endedAt;
        expectedCash = openingFloat.add(cashTaken).add(cashIn).subtract(cashOut);
        countedCash = counted;
        variance = counted.subtract(expectedCash);
        closeNote = clean(note);
    }

    /** The same for the journal and the stock issue, so doing it again finds what was done before. */
    public String sourceKey() { return "pos:shift:" + getId(); }

    public void journalPosted(long journal) { journalNumber = journal; }

    public void stockIssued(String issue) { stockIssueNumber = issue; }

    /** errors: what the ledger and inventory refused; none: all is posted, or there was nothing to post. */
    public void endPosting(List<String> errors) {
        posted = errors.isEmpty();
        postingError = posted ? null : String.join(" ", errors);
    }

    public ShiftStatus getStatus() { return status; }

    public String getNumber() { return number; }

    public UUID getTillId() { return tillId; }

    public String getTillCode() { return tillCode; }

    public String getCashier() { return cashier; }

    public OffsetDateTime getOpenedAt() { return openedAt; }

    public BigDecimal getOpeningFloat() { return openingFloat; }

    public BigDecimal getCashIn() { return cashIn; }

    public BigDecimal getCashOut() { return cashOut; }

    public OffsetDateTime getEndedAt() { return endedAt; }

    public OffsetDateTime getClosedAt() { return closedAt; }

    public BigDecimal getExpectedCash() { return expectedCash; }

    public BigDecimal getCountedCash() { return countedCash; }

    public BigDecimal getVariance() { return variance; }

    public String getCloseNote() { return closeNote; }

    public Long getJournalNumber() { return journalNumber; }

    public String getStockIssueNumber() { return stockIssueNumber; }

    public boolean isPosted() { return posted; }

    public String getPostingError() { return postingError; }
}
