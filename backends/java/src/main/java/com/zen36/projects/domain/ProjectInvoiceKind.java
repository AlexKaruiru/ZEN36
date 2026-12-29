package com.zen36.projects.domain;

import com.zen36.infrastructure.persistence.NumberedConverter;
import com.zen36.sharedkernel.Numbered;

public enum ProjectInvoiceKind implements Numbered {
    TimeAndMaterials, Milestone;

    /** 1 for the first: how the database keeps it. */
    @Override
    public int number() { return ordinal() + 1; }

    public static class Column extends NumberedConverter<ProjectInvoiceKind> {
        public Column() { super(values()); }
    }
}
