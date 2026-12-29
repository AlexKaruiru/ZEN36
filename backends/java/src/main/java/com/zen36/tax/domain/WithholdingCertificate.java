package com.zen36.tax.domain;

import static com.zen36.sharedkernel.Checks.unfit;

import com.zen36.infrastructure.auditing.AuditableEntity;
import com.zen36.sharedkernel.Checks;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.time.OffsetDateTime;
import java.time.ZoneOffset;

/** A withholding tax certificate (from iTax), received from a customer or issued to a supplier. */
@Entity
@Table(name = "withholding_certificates", schema = "tax")
public class WithholdingCertificate extends AuditableEntity {

    @Convert(converter = CertificateDirection.Column.class)
    @Column(name = "direction", nullable = false)
    private CertificateDirection direction;

    @Convert(converter = WithholdingKind.Column.class)
    @Column(name = "kind", nullable = false)
    private WithholdingKind kind;

    @Column(name = "certificate_no", nullable = false, length = 50)
    private String certificateNo;

    @Column(name = "date", nullable = false)
    private LocalDate date;

    @Column(name = "party_pin", nullable = false, length = 20)
    private String partyPin;

    @Column(name = "party_name", nullable = false, length = 200)
    private String partyName;

    @Column(name = "invoice_number", length = 50)
    private String invoiceNumber;

    @Column(name = "gross_amount", nullable = false, precision = 19, scale = 2)
    private BigDecimal grossAmount;

    @Column(name = "tax_withheld", nullable = false, precision = 19, scale = 2)
    private BigDecimal taxWithheld;

    @Column(name = "voided_by", length = 100)
    private String voidedBy;

    @Column(name = "voided_at")
    private OffsetDateTime voidedAt;

    @Column(name = "void_reason", length = 200)
    private String voidReason;

    protected WithholdingCertificate() { }

    public static WithholdingCertificate create(CertificateDirection direction, WithholdingKind kind, String certificateNo, LocalDate date, String partyPin, String partyName,
                                                String invoiceNumber, BigDecimal grossAmount, BigDecimal taxWithheld) {
        var invoice = Checks.clean(invoiceNumber);
        if (direction == null || kind == null || TaxErrors.badCode(certificateNo, 50) || TaxErrors.badCode(partyPin, 20) || unfit(partyName, 200) || Checks.longer(invoice, 50)
            || !TaxErrors.money(grossAmount) || grossAmount.signum() == 0 || !TaxErrors.money(taxWithheld) || taxWithheld.signum() == 0 || taxWithheld.compareTo(grossAmount) > 0) {
            throw TaxErrors.invalid("Certificate: direction, kind, number, PIN, party name, gross amount and tax withheld above 0 (no more than the gross), 2 decimals.").toException();
        }
        var c = new WithholdingCertificate();
        c.direction = direction;
        c.kind = kind;
        c.certificateNo = Checks.code(certificateNo);
        c.date = date;
        c.partyPin = Checks.code(partyPin);
        c.partyName = partyName.trim();
        c.invoiceNumber = invoice;
        c.grossAmount = grossAmount;
        c.taxWithheld = taxWithheld;
        return c;
    }

    /** Entered wrongly: it no longer counts, and its number can be entered again. The record itself stays. */
    public void markVoid(String reason, String by) {
        if (voidedAt != null) {
            throw TaxErrors.invalid("Certificate " + certificateNo + " is already voided.").toException();
        }
        if (unfit(reason, 200)) {
            throw TaxErrors.invalid("Voiding a certificate needs a reason (up to 200 characters).").toException();
        }
        voidedBy = by;
        voidedAt = OffsetDateTime.now(ZoneOffset.UTC);
        voidReason = reason.trim();
    }

    public CertificateDirection getDirection() { return direction; }

    public WithholdingKind getKind() { return kind; }

    public String getCertificateNo() { return certificateNo; }

    public LocalDate getDate() { return date; }

    public String getPartyPin() { return partyPin; }

    public String getPartyName() { return partyName; }

    public String getInvoiceNumber() { return invoiceNumber; }

    public BigDecimal getGrossAmount() { return grossAmount; }

    public BigDecimal getTaxWithheld() { return taxWithheld; }

    public String getVoidedBy() { return voidedBy; }

    public OffsetDateTime getVoidedAt() { return voidedAt; }

    public String getVoidReason() { return voidReason; }
}
