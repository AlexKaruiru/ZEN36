package com.zen36.hr.domain;

public enum ClockDeviceKind {
    /** A fingerprint or face reader. */
    Biometric,
    /** A reader of staff cards. */
    Card,
    Ussd;

    public ClockMethod method() { return ClockMethod.valueOf(name()); }
}
