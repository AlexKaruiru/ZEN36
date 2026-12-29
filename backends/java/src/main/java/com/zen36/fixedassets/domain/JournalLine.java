package com.zen36.fixedassets.domain;


import java.math.BigDecimal;

/** One side of what a document posts to the ledger. */
public record JournalLine(String account, BigDecimal debit, BigDecimal credit) {

    static JournalLine debit(String account, BigDecimal amount) { return new JournalLine(account, amount, BigDecimal.ZERO); }

    static JournalLine credit(String account, BigDecimal amount) { return new JournalLine(account, BigDecimal.ZERO, amount); }
}
