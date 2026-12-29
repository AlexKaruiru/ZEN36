package com.zen36.desk.domain;

import com.zen36.sharedkernel.Numbered;

/** How bad it is. */
public enum Severity implements Numbered {
    Low, Normal, High, Critical;

    @Override
    public int number() { return ordinal() + 1; }
}
