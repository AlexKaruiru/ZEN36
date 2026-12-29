package com.zen36.infrastructure.notifications;

import java.util.List;

/** What waits for a decision and is not a record with approval of its own, e.g. a person's hours (IWaitingSource in .NET). */
public interface WaitingSource {

    /** mine: what the caller entered and others decide on; else what the caller may decide on now. */
    List<WaitingApprovals.Waiting> waiting(boolean mine);
}
