package com.zen36.ledger.contracts;

import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.List;
import java.util.UUID;

/**
 * How other modules take back what they billed (Sales: goods returned) or were billed (Procurement: goods sent back), ITradeNoteBooking
 * in .NET. The note follows the approval policy ("fin.ar_credit_note", "fin.ap_debit_note") and posts once approved. Idempotent on source
 * module and reference (the caller's own number, max 50): calling again gives the same note.
 */
public interface TradeNoteBooking {

    /** For a posted customer invoice, and at most what was not credited on it before. */
    Booked creditInvoice(CreditInvoiceCommand command);

    /** For a posted supplier bill, and at most what was not debited on it before. */
    Booked debitBill(DebitBillCommand command);

    record CreditInvoiceCommand(String customerCode, UUID invoiceId, LocalDate date, String reference, String description, List<Receivables.Line> lines,
                                String sourceModule) { }

    record DebitBillCommand(String supplierCode, UUID billId, LocalDate date, String reference, String description, List<Payables.Line> lines,
                            String sourceModule) { }

    record Booked(UUID noteId, String number, BigDecimal grossTotal, boolean posted) { }
}
