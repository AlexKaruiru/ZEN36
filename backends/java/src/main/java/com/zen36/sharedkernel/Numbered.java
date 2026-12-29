package com.zen36.sharedkernel;

/** An enum the database keeps as a number that does not start at 0; the audit log then writes that number too. */
public interface Numbered {

    int number();
}
