package com.zen36.tax.domain;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.time.OffsetDateTime;
import java.time.ZoneOffset;

/** A sales invoice queued for the tax authority's e-invoicing (KRA eTIMS); the control number comes back on success. */
@Entity
@Table(name = "etims_documents", schema = "tax")
public class EtimsDocument extends AuditableEntity {

    @Column(name = "document_number", nullable = false, length = 30)
    private String documentNumber;

    @Column(name = "date", nullable = false)
    private LocalDate date;

    @Column(name = "customer_name", nullable = false, length = 200)
    private String customerName;

    @Column(name = "customer_pin", length = 20)
    private String customerPin;

    @Column(name = "net", nullable = false, precision = 19, scale = 2)
    private BigDecimal net;

    @Column(name = "tax", nullable = false, precision = 19, scale = 2)
    private BigDecimal tax;

    @Convert(converter = EtimsStatus.Column.class)
    @Column(name = "status", nullable = false)
    private EtimsStatus status = EtimsStatus.Pending;

    @Column(name = "attempts", nullable = false)
    private int attempts;

    @Column(name = "last_error", length = 500)
    private String lastError;

    @Column(name = "control_number", length = 100)
    private String controlNumber;

    @Column(name = "signature", length = 500)
    private String signature;

    @Column(name = "sent_at")
    private OffsetDateTime sentAt;

    protected EtimsDocument() { }

    public EtimsDocument(String documentNumber, LocalDate date, String customerName, String customerPin, BigDecimal net, BigDecimal tax) {
        this.documentNumber = documentNumber;
        this.date = date;
        this.customerName = customerName;
        this.customerPin = customerPin;
        this.net = net;
        this.tax = tax;
    }

    public void sent(String control, String signed) {
        status = EtimsStatus.Sent;
        attempts++;
        controlNumber = control;
        signature = signed;
        sentAt = OffsetDateTime.now(ZoneOffset.UTC);
        lastError = null;
    }

    public void failed(String error) {
        status = EtimsStatus.Failed;
        attempts++;
        lastError = error.length() > 500 ? error.substring(0, 500) : error;
    }

    /** It failed as often as allowed: gives it a fresh set of attempts. */
    public void retry() {
        status = EtimsStatus.Pending;
        attempts = 0;
    }

    public String getDocumentNumber() { return documentNumber; }

    public LocalDate getDate() { return date; }

    public String getCustomerName() { return customerName; }

    public String getCustomerPin() { return customerPin; }

    public BigDecimal getNet() { return net; }

    public BigDecimal getTax() { return tax; }

    public EtimsStatus getStatus() { return status; }

    public int getAttempts() { return attempts; }

    public String getLastError() { return lastError; }

    public String getControlNumber() { return controlNumber; }

    public String getSignature() { return signature; }

    public OffsetDateTime getSentAt() { return sentAt; }
}
