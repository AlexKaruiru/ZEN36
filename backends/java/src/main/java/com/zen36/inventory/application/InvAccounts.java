package com.zen36.inventory.application;


import com.zen36.inventory.domain.InvErrors;
import com.zen36.ledger.contracts.AccountChecks;
import java.util.List;

/** The account types inventory asks for. */
final class InvAccounts {

    static final AccountChecks CHECKS = new AccountChecks(InvErrors::accountNotFound, InvErrors::accountInactive, InvErrors::accountWrongType);

    static final List<String> ASSET = List.of("Asset");
    static final List<String> INCOME_OR_EXPENSE = List.of("Income", "Expense");
    /** Credited by a receipt: bank, payables clearing, or an equity/clearing account for opening stock. */
    static final List<String> RECEIPT_SOURCE = List.of("Asset", "Liability", "Equity");
    /** Debited by an issue: an expense, or an asset such as work in progress. */
    static final List<String> ISSUE_TARGET = List.of("Expense", "Asset");

    private InvAccounts() { }
}
