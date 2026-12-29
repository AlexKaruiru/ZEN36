package com.zen36.healthcare.domain;

import com.zen36.infrastructure.persistence.NumberedConverter;
import com.zen36.sharedkernel.Numbered;

/** Where an open visit waits (the outpatient queue). */
public enum VisitStage implements Numbered {
    Triage, Consultation, Laboratory, Imaging, Pharmacy, Ward, Billing;

    /** 1 for the first: how the database keeps it. */
    @Override
    public int number() { return ordinal() + 1; }

    public static class Column extends NumberedConverter<VisitStage> {
        public Column() { super(values()); }
    }
}
