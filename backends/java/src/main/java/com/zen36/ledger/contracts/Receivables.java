package com.zen36.ledger.contracts;

import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.List;
import java.util.UUID;

/** How other modules bill a customer (IReceivablesService and ICustomerDirectory in .NET). Invoices follow the approval policy. */
public interface Receivables {

    InvoiceCreated createInvoice(CreateInvoiceCommand command);

    /** Null when the code does not exist. */
    CustomerInfo customer(String customerCode);

    /** What the customer may owe and owes now, in the customer's currency. Null when the code does not exist. */
    CustomerCredit credit(String customerCode);

    /** The customer's invoice with this reference in any status, or null: lets a caller find it again after its own save failed. */
    ExistingInvoice findInvoice(String customerCode, String reference);

    /** Creates the customer when the code is new; an existing one is left as it is. */
    void ensureCustomer(String code, String name, String currencyCode, String receivableAccountCode);

    /** By code, for the lists in other modules' forms; those no longer in use included (ICustomerList in .NET). */
    List<Payables.PartyName> customers();

    record CustomerInfo(String code, String name, String currencyCode, boolean isBaseCurrency, boolean isActive) { }

    /** limit null: none. owes: unpaid invoices, those waiting for approval included. overdue: of that, past its due date today; oldestDueDate of those, null: none. */
    record CustomerCredit(BigDecimal limit, BigDecimal owes, BigDecimal overdue, LocalDate oldestDueDate) { }

    /** Rejected: refused at approval, for good; the caller may free what it billed and bill it again under a new reference. */
    record ExistingInvoice(UUID invoiceId, String number, BigDecimal grossTotal, boolean posted, boolean rejected) { }

    /** creditChecked: the caller checked the credit limit before it delivered, so the invoice is not refused for it. */
    record CreateInvoiceCommand(String customerCode, LocalDate invoiceDate, String reference, String description, List<Line> lines, String sourceModule, boolean creditChecked) {
        public CreateInvoiceCommand(String customerCode, LocalDate invoiceDate, String reference, String description, List<Line> lines, String sourceModule) {
            this(customerCode, invoiceDate, reference, description, lines, sourceModule, false);
        }
    }

    /** Tax is added on top of quantity x price when taxCode is given. */
    record Line(String description, String incomeAccountCode, BigDecimal quantity, BigDecimal unitPrice, String taxCode) { }

    record InvoiceCreated(UUID invoiceId, String number, BigDecimal grossTotal, boolean posted) { }
}
