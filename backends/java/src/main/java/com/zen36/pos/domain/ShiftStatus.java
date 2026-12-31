package com.zen36.pos.domain;

public enum ShiftStatus {
    Open,
    /** Selling has ended and the till is free for the next shift; the drawer is still to be counted. */
    Counting,
    Closed
}
