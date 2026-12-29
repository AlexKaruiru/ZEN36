package com.zen36.sales.domain;

public enum QuoteOutcome {

    /** The customer has not answered. Past its last day it can only be extended. */
    Open,

    /** An order was made from it. */
    Ordered,

    Declined
}
