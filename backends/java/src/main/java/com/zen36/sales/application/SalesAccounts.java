package com.zen36.sales.application;

import static com.zen36.sharedkernel.Checks.clean;

import com.zen36.ledger.contracts.AccountChecks.Wanted;
import com.zen36.ledger.contracts.AccountChecks;
import com.zen36.ledger.contracts.ChartOfAccounts;
import com.zen36.sales.domain.SalesErrors;
import java.util.List;

/** The accounts sales asks for. */
final class SalesAccounts {

    static final AccountChecks CHECKS = new AccountChecks(SalesErrors::accountNotFound, SalesErrors::accountInactive, SalesErrors::accountWrongType);
    static final List<String> INCOME = List.of("Income");
    private static final List<String> EXPENSE = List.of("Expense");

    private SalesAccounts() { }

    /** Cost of sales, checked. */
    static String costOfSales(ChartOfAccounts chart, SalesOptions options) {
        var code = clean(options.costOfSalesAccountCode());
        if (code == null) {
            throw SalesErrors.COST_OF_SALES_ACCOUNT_NOT_SET.toException();
        }
        CHECKS.check(chart, new Wanted(code, EXPENSE));
        return code;
    }
}
