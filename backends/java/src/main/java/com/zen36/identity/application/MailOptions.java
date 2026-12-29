package com.zen36.identity.application;

/**
 * zen36.mail.*. This backend can only write messages to pickupFolder (as .eml files) so far: sending through a mail server needs a library
 * that is not here yet, so without a folder mail counts as not set up. Never puts mail for a real server in the queue it cannot empty.
 */
public record MailOptions(String from, String pickupFolder, String onlyTo, Integer maxAttempts) {

    public MailOptions {
        from = from == null ? "" : from.trim();
        pickupFolder = pickupFolder == null ? "" : pickupFolder.trim();
        onlyTo = onlyTo == null ? "" : onlyTo.trim();
        maxAttempts = maxAttempts == null ? 5 : maxAttempts;
    }

    /** With onlyTo, .NET sends to those addresses for real: that is not for this backend. */
    public boolean isReady() { return !from.isEmpty() && !pickupFolder.isEmpty() && onlyTo.isEmpty(); }
}
