package com.zen36.tax.domain;


import com.zen36.infrastructure.persistence.NumberedConverter;
import com.zen36.sharedkernel.Numbered;

/**
 * How a return's figures are worked out. Vat: from posted sales and purchases (output - input - withholding VAT credits - credit brought forward).
 * WithholdingTax and WithholdingVat: the sum of such certificates issued in the month. Manual: an amount, entered or from payroll (PAYE, NSSF, SHIF,
 * housing levy, turnover tax).
 */
public enum ObligationKind implements Numbered {
    Vat, WithholdingTax, WithholdingVat, Manual;

    /** 1 for the first: how the database keeps it. */
    @Override
    public int number() { return ordinal() + 1; }

    public static class Column extends NumberedConverter<ObligationKind> {
        public Column() { super(values()); }
    }
}
