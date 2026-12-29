package com.zen36.fixedassets.domain;


/**
 * StraightLine: (cost - residual) / useful life, every month; the last month takes the rounding rest.
 * ReducingBalance: net book value x annual rate / 12, every month, never below the residual value.
 */
public enum DepreciationMethod { StraightLine, ReducingBalance }
