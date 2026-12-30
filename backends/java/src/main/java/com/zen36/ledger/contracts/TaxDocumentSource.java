package com.zen36.ledger.contracts;

import com.zen36.ledger.contracts.TaxRegister.TaxDocument;
import java.time.LocalDate;
import java.util.List;

/**
 * A module that sells without customer invoices (till receipts) adds its taxed sales to {@link TaxRegister} with this, so that they reach the VAT return
 * and eTIMS (ITaxDocumentSource in .NET).
 */
public interface TaxDocumentSource {

    /** Posted documents dated from..to in base currency. taxRate may stay 0: the register fills it in from the tax code. */
    List<TaxDocument> taxDocuments(LocalDate from, LocalDate to);
}
