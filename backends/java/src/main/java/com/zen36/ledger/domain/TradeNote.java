package com.zen36.ledger.domain;

import com.zen36.infrastructure.auditing.AuditNamed;
import com.zen36.infrastructure.auditing.ApprovableEntity;
import jakarta.persistence.CascadeType;
import jakarta.persistence.Column;
import jakarta.persistence.Entity;
import jakarta.persistence.EnumType;
import jakarta.persistence.Enumerated;
import jakarta.persistence.OneToMany;
import jakarta.persistence.OrderBy;
import jakarta.persistence.Table;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.ArrayList;
import java.util.List;
import java.util.UUID;
import org.hibernate.annotations.SQLRestriction;

/**
 * A credit note to a customer or a debit note to a supplier: takes back all or part of an invoice or bill, or gives credit on its own.
 * Maker-checker; when Approved it posts the mirror image of the invoice and settles what is still owed on it. Whatever is left is
 * credit, for other invoices or to be refunded.
 */
@Entity
@Table(name = "trade_notes", schema = "ledger")
@SQLRestriction("is_deleted = false")
public class TradeNote extends ApprovableEntity implements CreditSource, AuditNamed {

    /** One priced line, tax already worked out in the party's currency. */
    public record LineSpec(String description, String accountCode, BigDecimal quantity, BigDecimal unitPrice, String taxCode, BigDecimal net, BigDecimal tax,
                           BigDecimal baseNet) { }

    /** Everything of a note but its number, checked by the service. */
    public record Spec(UUID partyId, String partyCode, String currencyCode, LocalDate date, OpenDocument document, String partyNumber, String description,
                       List<LineSpec> lines) { }

    @Enumerated(EnumType.STRING)
    @Column(name = "side", nullable = false, length = 10)
    private TradeSide side;

    @Column(name = "number", nullable = false, length = 20)
    private String number;

    @Column(name = "customer_id")
    private UUID customerId;

    @Column(name = "supplier_id")
    private UUID supplierId;

    @Column(name = "party_code", nullable = false, length = 20)
    private String partyCode;

    @Column(name = "date", nullable = false)
    private LocalDate date;

    @Column(name = "ar_invoice_id")
    private UUID arInvoiceId;

    @Column(name = "ap_bill_id")
    private UUID apBillId;

    /** Of the invoice or bill it is for. */
    @Column(name = "document_number", length = 20)
    private String documentNumber;

    /** The supplier's own credit note number, on debit notes. */
    @Column(name = "party_number", length = 50)
    private String partyNumber;

    /** Licence code of the module it comes from; null when it was entered here. */
    @Column(name = "source_module", length = 20)
    private String sourceModule;

    /** That module's own number, e.g. of a return. */
    @Column(name = "reference", length = 50)
    private String reference;

    @Column(name = "currency_code", nullable = false, length = 3)
    private String currencyCode;

    @Column(name = "description", nullable = false, length = 200)
    private String description;

    @Column(name = "net_total", nullable = false, precision = 19, scale = 4)
    private BigDecimal netTotal;

    @Column(name = "tax_total", nullable = false, precision = 19, scale = 4)
    private BigDecimal taxTotal;

    @Column(name = "gross_total", nullable = false, precision = 19, scale = 4)
    private BigDecimal grossTotal;

    /** Settled on invoices or refunded so far. */
    @Column(name = "credit_used", nullable = false, precision = 19, scale = 4)
    private BigDecimal creditUsed = BigDecimal.ZERO;

    /** Of the invoice it is for, else of its own date; set when posted. */
    @Column(name = "exchange_rate", precision = 18, scale = 8)
    private BigDecimal exchangeRate;

    @Column(name = "rate_date")
    private LocalDate rateDate;

    @Column(name = "journal_id")
    private UUID journalId;

    @OneToMany(mappedBy = "parent", cascade = CascadeType.PERSIST, orphanRemoval = true)
    @OrderBy("lineNo")
    private List<TradeNoteLine> lines = new ArrayList<>();

    protected TradeNote() { }

    /** Two classes in .NET, and so two names in the audit log. */
    public static String auditName(TradeSide side) { return side == TradeSide.Receivable ? "ArCreditNote" : "ApDebitNote"; }

    @Override
    public String auditName() { return auditName(side); }

    public static String recordType(TradeSide side) { return side == TradeSide.Receivable ? "fin.ar_credit_note" : "fin.ap_debit_note"; }

    public static TradeNote create(TradeSide side, String number, Spec spec) {
        if (Rules.blank(spec.description())) {
            throw LedgerErrors.NOTE_DESCRIPTION_REQUIRED.toException();
        }
        if (spec.lines().isEmpty()) {
            throw LedgerErrors.NOTE_NEEDS_LINES.toException();
        }
        var note = new TradeNote();
        for (var i = 0; i < spec.lines().size(); i++) {
            var l = spec.lines().get(i);
            if (l.quantity().signum() <= 0 || l.unitPrice().signum() < 0 || l.net().signum() < 0 || l.tax().signum() < 0 || Rules.blank(l.description())
                || Rules.blank(l.accountCode())) {
                throw LedgerErrors.noteLineInvalid(i + 1).toException();
            }
            note.lines.add(new TradeNoteLine(note, i + 1, l));
        }
        note.netTotal = Rules.sum(spec.lines(), LineSpec::net);
        note.taxTotal = Rules.sum(spec.lines(), LineSpec::tax);
        note.grossTotal = note.netTotal.add(note.taxTotal);
        if (note.grossTotal.signum() <= 0) {
            throw LedgerErrors.NOTE_ZERO.toException();
        }
        var document = spec.document();
        if (document != null) {
            checkDocument(document, spec.partyId(), spec.date(), note.grossTotal);
        }
        var receivable = side == TradeSide.Receivable;
        note.side = side;
        note.number = number;
        note.customerId = receivable ? spec.partyId() : null;
        note.supplierId = receivable ? null : spec.partyId();
        note.partyCode = spec.partyCode();
        note.currencyCode = spec.currencyCode();
        note.date = spec.date();
        note.arInvoiceId = receivable && document != null ? document.getId() : null;
        note.apBillId = !receivable && document != null ? document.getId() : null;
        note.documentNumber = document == null ? null : document.getNumber();
        note.partyNumber = Rules.clean(spec.partyNumber());
        note.description = spec.description().trim();
        return note;
    }

    private static void checkDocument(OpenDocument document, UUID partyId, LocalDate date, BigDecimal gross) {
        if (!document.partyId().equals(partyId)) {
            throw LedgerErrors.documentOfAnotherParty(document.getNumber()).toException();
        }
        if (!document.isPosted()) {
            throw LedgerErrors.documentNotPosted(document.getNumber()).toException();
        }
        if (date.isBefore(document.date())) {
            throw LedgerErrors.dateBefore(document.getNumber(), document.date()).toException();
        }
        var left = document.getGrossTotal().subtract(document.getAmountCredited());
        if (gross.compareTo(left) > 0) {
            throw LedgerErrors.noteTooLarge(document.getNumber(), left).toException();
        }
    }

    public void setSource(String module, String theirReference) {
        sourceModule = module;
        reference = theirReference;
    }

    /** Takes over everything but the number from a freshly checked copy, while this one still waits. flush: the old lines must go before the new ones. */
    public void correct(TradeNote copy, Runnable flush) {
        if (sourceModule != null) {
            throw LedgerErrors.fromOtherModule(number).toException();
        }
        checkCanCorrect();
        lines.clear();
        flush.run();
        customerId = copy.customerId;
        supplierId = copy.supplierId;
        partyCode = copy.partyCode;
        currencyCode = copy.currencyCode;
        date = copy.date;
        arInvoiceId = copy.arInvoiceId;
        apBillId = copy.apBillId;
        documentNumber = copy.documentNumber;
        partyNumber = copy.partyNumber;
        description = copy.description;
        netTotal = copy.netTotal;
        taxTotal = copy.taxTotal;
        grossTotal = copy.grossTotal;
        copy.lines.forEach(l -> lines.add(l.of(this)));
        markEdited();
    }

    /**
     * Counts it against its invoice or bill, which must be locked and may have been paid or credited since the note was entered.
     * Gives how much of what was still owed it settles.
     */
    public BigDecimal settleDocument(OpenDocument document) {
        checkDocument(document, partyId(), date, grossTotal);
        var settles = grossTotal.min(document.outstanding());
        if (settles.signum() > 0) {
            document.applyPayment(settles);
        }
        document.addCredited(grossTotal);
        return settles;
    }

    public void markPosted(UUID journal, BigDecimal rate, LocalDate dateOfRate) {
        if (!isApproved() || isPosted()) {
            throw LedgerErrors.notPostable(number).toException();
        }
        journalId = journal;
        exchangeRate = rate;
        rateDate = dateOfRate;
    }

    @Override
    public void useCredit(BigDecimal amount) {
        checkCredit(amount);
        creditUsed = creditUsed.add(amount);
    }

    public boolean isPosted() { return journalId != null; }

    @Override
    public Kind kind() { return Kind.Note; }

    @Override
    public UUID partyId() { return customerId != null ? customerId : supplierId; }

    @Override
    public String partyCode() { return partyCode; }

    @Override
    public LocalDate date() { return date; }

    @Override
    public BigDecimal getAmount() { return grossTotal; }

    @Override
    public BigDecimal available() { return isPosted() ? grossTotal.subtract(creditUsed) : BigDecimal.ZERO; }

    public UUID documentId() { return arInvoiceId != null ? arInvoiceId : apBillId; }
    public TradeSide getSide() { return side; }
    public String getNumber() { return number; }
    public String getDocumentNumber() { return documentNumber; }
    public String getPartyNumber() { return partyNumber; }
    public String getSourceModule() { return sourceModule; }
    public String getReference() { return reference; }
    public String getCurrencyCode() { return currencyCode; }
    public String getDescription() { return description; }
    public BigDecimal getNetTotal() { return netTotal; }
    public BigDecimal getTaxTotal() { return taxTotal; }
    public BigDecimal getGrossTotal() { return grossTotal; }
    public BigDecimal getExchangeRate() { return exchangeRate; }
    public LocalDate getRateDate() { return rateDate; }
    public UUID getJournalId() { return journalId; }
    public List<TradeNoteLine> getLines() { return lines; }
}
