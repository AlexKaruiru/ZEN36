package com.zen36.infrastructure.notifications;

import java.time.LocalDate;
import java.util.List;

/**
 * A module with dates to watch provides one (IReminderSource in .NET). It gives everything that is near or late; the core remembers what
 * it told: when it first shows up, on the day itself, and once when it is late.
 */
public interface Reminders {

    /** user: who it is for; null = everyone with the permission. */
    record Reminder(String kind, String id, String number, String name, LocalDate due, String path, String permission, String user) { }

    List<Reminder> due(LocalDate today);
}
