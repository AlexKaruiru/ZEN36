package com.zen36.ledger.application;

import org.springframework.boot.context.properties.ConfigurationProperties;

/**
 * zen36.ledger.*: realizedFxAccountCode takes realised exchange gains and losses; retainedEarningsAccountCode is the Equity
 * account year-end close moves the year's result into. Same as "Ledger" in .NET.
 */
@ConfigurationProperties("zen36.ledger")
public record LedgerOptions(String realizedFxAccountCode, String retainedEarningsAccountCode) { }
