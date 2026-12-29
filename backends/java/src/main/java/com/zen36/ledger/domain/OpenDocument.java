package com.zen36.ledger.domain;

import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.UUID;

/** An invoice or a bill, as something that can be paid or credited (IOpenDocument in .NET). */
public interface OpenDocument {

    UUID getId();

    String getNumber();

    UUID partyId();

    LocalDate date();

    BigDecimal getGrossTotal();

    BigDecimal outstanding();

    /** Total of the posted credit (debit) notes made for it. */
    BigDecimal getAmountCredited();

    BigDecimal getExchangeRate();

    boolean isPosted();

    void applyPayment(BigDecimal amount);

    void addCredited(BigDecimal amount);
}
