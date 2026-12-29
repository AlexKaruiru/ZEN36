package com.zen36.desk.domain;

import com.zen36.sharedkernel.Numbered;

/** What a stage means, whatever a client calls it: the deadlines, the news and the figures go by this. */
public enum StageKind implements Numbered {
    New, Assigned, InProgress, Reopened, Solved, Testing, Closed;

    @Override
    public int number() { return ordinal() + 1; }

    public TicketStatus status() {
        return switch (this) {
            case New, Assigned -> TicketStatus.Open;
            case InProgress, Reopened -> TicketStatus.InProgress;
            case Solved -> TicketStatus.Resolved;
            case Testing -> TicketStatus.Testing;
            case Closed -> TicketStatus.Closed;
        };
    }
}
