package com.zen36.procurement.domain;

public enum OrderState {

    Open,

    /** Fully invoiced, or closed early by a user: nothing more is received; what was received can still be invoiced. */
    Closed,

    /** Cancelled before anything was received. */
    Cancelled
}
