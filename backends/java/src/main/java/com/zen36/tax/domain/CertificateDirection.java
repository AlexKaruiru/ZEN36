package com.zen36.tax.domain;


import com.zen36.infrastructure.persistence.NumberedConverter;
import com.zen36.sharedkernel.Numbered;

/**
 * Received: a customer withheld tax from what they paid us (a credit for us).
 * Issued: we withheld tax from a supplier's payment (we owe it to the tax authority).
 */
public enum CertificateDirection implements Numbered {
    Received, Issued;

    /** 1 for the first: how the database keeps it. */
    @Override
    public int number() { return ordinal() + 1; }

    public static class Column extends NumberedConverter<CertificateDirection> {
        public Column() { super(values()); }
    }
}
