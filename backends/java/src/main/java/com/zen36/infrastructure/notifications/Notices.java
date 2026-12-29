package com.zen36.infrastructure.notifications;

import java.time.OffsetDateTime;
import java.util.List;

/** A module whose own log says what happened provides one (INoticeSource in .NET). Read in the background every few seconds. */
public interface Notices {

    /**
     * Something that happened and that one person should hear about at once.
     *
     * @param kind e.g. "ticket.assigned"; the frontend has the words
     * @param key the same for the same news: it is told once
     * @param permission only told to a user who has it
     */
    record Notice(String kind, String key, String user, String permission, String number, String name, String path, String actor, String remarks) { }

    /** Everything since then; what was told already may be in it again. */
    List<Notice> since(OffsetDateTime since);
}
