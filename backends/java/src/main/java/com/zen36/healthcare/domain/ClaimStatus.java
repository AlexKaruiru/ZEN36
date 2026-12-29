package com.zen36.healthcare.domain;

import com.zen36.infrastructure.persistence.NumberedConverter;
import com.zen36.sharedkernel.Numbered;

public enum ClaimStatus implements Numbered {
    NotAClaim, Pending, Submitted;

    /** 0 for the first: how the database keeps it. */
    @Override
    public int number() { return ordinal(); }

    public static class Column extends NumberedConverter<ClaimStatus> {
        public Column() { super(values()); }
    }
}
