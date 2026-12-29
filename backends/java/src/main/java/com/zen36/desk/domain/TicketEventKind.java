package com.zen36.desk.domain;

import com.zen36.sharedkernel.Numbered;

/** A step in the life of a ticket. */
public enum TicketEventKind implements Numbered {
    Created, Edited, Assigned, Started, Commented, FileAdded, FileRemoved, AnswerLate, Escalated, Resolved, Reopened, Closed, Deleted,
    /** To another stage without any of the above. */
    Moved;

    @Override
    public int number() { return ordinal() + 1; }
}
