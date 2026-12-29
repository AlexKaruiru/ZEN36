package com.zen36.projects.domain;

import com.zen36.infrastructure.persistence.NumberedConverter;
import com.zen36.sharedkernel.Numbered;

public enum ProjectStatus implements Numbered {
    Active, OnHold, Completed, Closed;

    /** 1 for the first: how the database keeps it. */
    @Override
    public int number() { return ordinal() + 1; }

    public static class Column extends NumberedConverter<ProjectStatus> {
        public Column() { super(values()); }
    }
}
