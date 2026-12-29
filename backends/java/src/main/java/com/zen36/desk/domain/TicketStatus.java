package com.zen36.desk.domain;

import com.zen36.sharedkernel.Numbered;

/** Where a ticket stands, whatever the client calls the stage. */
public enum TicketStatus implements Numbered {
    Open, InProgress, Resolved, Closed,
    /** Solved, and being checked. It does not close by itself. */
    Testing;

    @Override
    public int number() { return ordinal() + 1; }
}
