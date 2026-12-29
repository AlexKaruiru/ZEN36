package com.zen36.hr.domain;

public enum ClearanceState {
    Open,
    /** Given back, settled, or not needed. */
    Done,
    /** Not given back: the amount comes off the final pay. */
    Charged
}
