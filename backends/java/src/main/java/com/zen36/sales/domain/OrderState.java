package com.zen36.sales.domain;

public enum OrderState {

    Open,

    /** Fully invoiced, or closed early by a user: nothing more is delivered; what was delivered can still be invoiced. */
    Closed,

    /** Cancelled before anything was delivered. */
    Cancelled
}
