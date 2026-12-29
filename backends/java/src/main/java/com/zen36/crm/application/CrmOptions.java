package com.zen36.crm.application;

import com.zen36.crm.domain.TicketPriority;

/**
 * zen36.crm.*, the same as "Crm" in .NET.
 *
 * @param currencyCode what a new opportunity starts with; the form may change it (KES)
 * @param lowResolveHours resolve-by time of a new ticket, in hours, per priority (72, 24, 8 and 4)
 */
public record CrmOptions(String currencyCode, Integer lowResolveHours, Integer normalResolveHours, Integer highResolveHours, Integer urgentResolveHours) {

    public CrmOptions {
        currencyCode = currencyCode == null ? "KES" : currencyCode;
        lowResolveHours = lowResolveHours == null ? 72 : lowResolveHours;
        normalResolveHours = normalResolveHours == null ? 24 : normalResolveHours;
        highResolveHours = highResolveHours == null ? 8 : highResolveHours;
        urgentResolveHours = urgentResolveHours == null ? 4 : urgentResolveHours;
    }

    int resolveHours(TicketPriority priority) {
        return Math.max(1, switch (priority) {
            case Urgent -> urgentResolveHours;
            case High -> highResolveHours;
            case Normal -> normalResolveHours;
            case Low -> lowResolveHours;
        });
    }
}
