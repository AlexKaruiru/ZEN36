package com.zen36.ledger.domain;

import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.UUID;

/** A receipt, payment or note with credit that may be left over (ICreditSource in .NET). */
public interface CreditSource {

    /** Settlement: the part of a receipt or payment not used for an invoice. Note: a credit or debit note. */
    enum Kind { Settlement, Note }

    UUID getId();

    String getNumber();

    Kind kind();

    UUID partyId();

    String partyCode();

    LocalDate date();

    String getCurrencyCode();

    BigDecimal getAmount();

    /** What may still be used or refunded; 0 until it is posted. */
    BigDecimal available();

    BigDecimal getExchangeRate();

    void useCredit(BigDecimal amount);

    default void checkCredit(BigDecimal amount) {
        if (amount.signum() <= 0 || amount.compareTo(available()) > 0) {
            throw LedgerErrors.creditTooSmall(getNumber(), available()).toException();
        }
    }
}
