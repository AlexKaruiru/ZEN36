package com.zen36.hr.domain;

public enum PayMethod {
    /** An amount set per employee. */
    Fixed,
    /** Rate % of the basis, optionally capped. */
    Percent,
    /** Progressive bands on the basis (income tax), less a relief, never below 0, optionally capped. */
    Bands,
    /** The same amount for everybody who is paid, from the rate in force (a training levy per head). */
    Flat
}
