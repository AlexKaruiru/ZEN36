package com.zen36.ledger.contracts;

import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.List;
import java.util.UUID;

/** How other modules book what we owe a supplier (IPayablesService in .NET). Bills follow the approval policy. */
public interface Payables {

    BillCreated createBill(CreateBillCommand command);

    /** Null when the code does not exist. */
    SupplierInfo supplier(String supplierCode);

    /** The bill already booked for this supplier invoice number in any status, or null. */
    ExistingBill findBill(String supplierCode, String supplierInvoiceNumber);

    /** By code, for the lists in other modules' forms; those no longer in use included, since old documents still name them (ISupplierList in .NET). */
    List<PartyName> suppliers();

    record PartyName(String code, String name, String currencyCode, boolean isActive) { }

    record SupplierInfo(String code, String name, String currencyCode, boolean isBaseCurrency, boolean isActive) { }

    record ExistingBill(UUID billId, String number, String reference, BigDecimal grossTotal, boolean posted) { }

    record CreateBillCommand(String supplierCode, String supplierInvoiceNumber, LocalDate billDate, String reference, String description, List<Line> lines,
                             String sourceModule) { }

    /**
     * Input tax is added on top of quantity x price when taxCode is given. baseNet, for foreign currency only: what the line clears on its account in
     * the base currency, when the caller booked it there earlier at another rate (goods received before the bill). The difference to the bill's own
     * rate is a realised exchange gain or loss. Null: at the bill's rate.
     */
    record Line(String description, String expenseAccountCode, BigDecimal quantity, BigDecimal unitPrice, String taxCode, BigDecimal baseNet) {
        public Line(String description, String expenseAccountCode, BigDecimal quantity, BigDecimal unitPrice, String taxCode) {
            this(description, expenseAccountCode, quantity, unitPrice, taxCode, null);
        }
    }

    record BillCreated(UUID billId, String number, BigDecimal grossTotal, boolean posted) { }
}
