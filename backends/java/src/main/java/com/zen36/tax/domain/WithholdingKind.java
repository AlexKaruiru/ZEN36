package com.zen36.tax.domain;


import com.zen36.infrastructure.persistence.NumberedConverter;
import com.zen36.sharedkernel.Numbered;

/** What was withheld. */
public enum WithholdingKind implements Numbered {
    IncomeTax, Vat;

    /** 1 for the first: how the database keeps it. */
    @Override
    public int number() { return ordinal() + 1; }

    public static class Column extends NumberedConverter<WithholdingKind> {
        public Column() { super(values()); }
    }
}
