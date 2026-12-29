package com.zen36.hr.domain;

/** How somebody clocked in or out. A client switches on the ones they use (Hr:ClockWith); Manual always works. */
public enum ClockMethod {
    /** With the changing code on the screen at a work place. */
    Scan,
    /** In the app, at a work place by the location of the phone. */
    AtPlace,
    /** In the app, somewhere else, by staff who may. */
    Remote,
    /** A button in the app, without looking where they are. */
    App,
    /** Staff number and PIN on a shared tablet at a work place. */
    Pin,
    Biometric,
    Card,
    Ussd,
    /** Entered by HR. */
    Manual
}
