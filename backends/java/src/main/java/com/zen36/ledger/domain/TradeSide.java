package com.zen36.ledger.domain;

/** Receivables and payables are each other's mirror image: the same rules, debit and credit the other way round. */
public enum TradeSide {
    Receivable, Payable;

    /** +1 for receivables, -1 for payables: amounts above 0 are debits (see DocumentSupport.line). */
    public int sign() { return this == Receivable ? 1 : -1; }
}
