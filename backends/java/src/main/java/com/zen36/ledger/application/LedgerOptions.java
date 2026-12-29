package com.zen36.ledger.application;

/**
 * zen36.ledger.*: realizedFxAccountCode takes realised exchange gains and losses; retainedEarningsAccountCode is the Equity
 * account year-end close moves the year's result into. Same as "Ledger" in .NET.
 */
public record LedgerOptions(String realizedFxAccountCode, String retainedEarningsAccountCode) { }
