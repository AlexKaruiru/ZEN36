package com.zen36.fixedassets.domain;


/**
 * Addition (capital improvement): Dr asset cost, Cr the funding account. Revaluation (up): Dr asset cost, Cr revaluation reserve.
 * Impairment (write-down): Dr impairment expense, Cr accumulated depreciation and impairment.
 */
public enum AdjustmentKind { Addition, Revaluation, Impairment }
