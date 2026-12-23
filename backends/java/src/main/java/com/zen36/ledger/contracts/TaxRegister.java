package com.zen36.ledger.contracts;

import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.List;

/** Posted sales invoices and purchase bills in base currency, for tax returns (ITaxRegister in .NET). */
public interface TaxRegister {

    /** Dated from..to, oldest first. */
    List<TaxDocument> taxDocuments(LocalDate from, LocalDate to);

    enum Kind { Sale, Purchase }

    /** partyInvoiceNumber: for purchases, the supplier's own number. partyPin: customer or supplier tax number, if recorded. */
    record TaxDocument(Kind kind, String number, String partyInvoiceNumber, LocalDate date, String partyCode, String partyName, String partyPin,
                       String currencyCode, String description, List<TaxLine> lines) { }

    /** taxCode is null for untaxed lines. */
    record TaxLine(String description, String taxCode, BigDecimal taxRate, BigDecimal net, BigDecimal tax) { }
}
