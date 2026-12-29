package com.zen36.crm.domain;

import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.fits;
import static com.zen36.sharedkernel.Checks.longer;
import static com.zen36.sharedkernel.Checks.unfit;

import com.zen36.sharedkernel.Error;
import java.util.Locale;
import java.math.BigDecimal;
import java.util.UUID;

/** Same codes and messages as CrmErrors in .NET. */
public final class CrmErrors {

    private CrmErrors() { }

    public static final Error TEXT_INVALID = Error.validation("crm.text_invalid", "Names and subjects 1 to 200 characters; e-mail 254, phone 30, codes and sources 50; notes max 2000.");

    public static final Error EMAIL_INVALID = Error.validation("crm.email_invalid", "E-mail address is not valid.");

    public static final Error AMOUNT_INVALID = Error.validation("crm.amount_invalid", "Amounts are 0 or more with at most 2 decimals and a 3-letter currency.");

    public static final Error PROBABILITY_INVALID = Error.validation("crm.probability_invalid", "Probability is 0 to 100.");

    public static final Error ACTIVITY_TARGET_REQUIRED = Error.validation("crm.activity_target_required", "An activity is for exactly one lead, account or opportunity.");

    public static Error accountNotFound(UUID id) { return Error.notFound("crm.account_not_found", "Account " + id + " was not found."); }

    public static Error contactNotFound(UUID id) { return Error.notFound("crm.contact_not_found", "Contact " + id + " was not found."); }

    public static Error leadNotFound(UUID id) { return Error.notFound("crm.lead_not_found", "Lead " + id + " was not found."); }

    public static Error opportunityNotFound(UUID id) { return Error.notFound("crm.opportunity_not_found", "Opportunity " + id + " was not found."); }

    public static Error activityNotFound(UUID id) { return Error.notFound("crm.activity_not_found", "Activity " + id + " was not found."); }

    public static Error ticketNotFound(UUID id) { return Error.notFound("crm.ticket_not_found", "Ticket " + id + " was not found."); }

    public static final Error CONTACT_OF_OTHER = Error.validation("crm.contact_of_other", "The contact belongs to another account.");

    public static final Error DONE_IN_FUTURE = Error.validation("crm.done_in_future", "The day it was done cannot be in the future.");

    public static Error accountNameTaken(String name) { return Error.conflict("crm.account_name_taken", "An account named " + name + " already exists."); }

    public static Error leadClosed(String number) { return Error.rule("crm.lead_closed", "Lead " + number + " is already converted or disqualified."); }

    public static Error opportunityClosed(String number) { return Error.rule("crm.opportunity_closed", "Opportunity " + number + " is already won or lost."); }

    public static Error stageInvalid(String number) { return Error.rule("crm.stage_invalid", "Opportunity " + number + ": use win/lose to close; the stage must change."); }

    public static final Error ACTIVITY_DONE = Error.rule("crm.activity_done", "The activity is already done.");

    public static Error ticketStatusInvalid(String number, TicketStatus from, TicketStatus to) { return Error.rule("crm.ticket_status_invalid", "Ticket " + number + ": cannot move from " + from + " to " + to + "."); }

    /** Without spaces around it, at most so long. */
    static String text(String value, int max) {
        if (unfit(value, max)) {
            throw TEXT_INVALID.toException();
        }
        return value.trim();
    }

    /** Null when empty. */
    static String optional(String value, int max) {
        var clean = clean(value);
        if (longer(clean, max)) {
            throw TEXT_INVALID.toException();
        }
        return clean;
    }

    /** Null when empty. A light check only (one @, a dot after it, no spaces); real proof is a bounce-free send. */
    static String email(String value) {
        if (value == null) {
            return null;
        }
        var at = value.indexOf('@');
        if (value.contains(" ") || at <= 0 || at != value.lastIndexOf('@') || value.indexOf('.', at) <= at + 1 || value.endsWith(".")) {
            throw EMAIL_INVALID.toException();
        }
        return value.toLowerCase(Locale.ROOT);
    }

    static BigDecimal amount(BigDecimal amount) {
        if (amount != null && (amount.signum() < 0 || !fits(amount, 2))) {
            throw AMOUNT_INVALID.toException();
        }
        return amount;
    }
}
