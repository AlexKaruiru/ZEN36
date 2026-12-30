package com.zen36.procurement.application;

import static com.zen36.sharedkernel.Checks.clean;

import com.zen36.ledger.contracts.AccountChecks.Wanted;
import com.zen36.ledger.contracts.AccountChecks;
import com.zen36.ledger.contracts.ChartOfAccounts;
import com.zen36.procurement.domain.ProcErrors;
import java.util.List;

/** The accounts procurement asks for. */
final class ProcAccounts {

    static final AccountChecks CHECKS = new AccountChecks(ProcErrors::accountNotFound, ProcErrors::accountInactive, ProcErrors::accountWrongType);
    static final List<String> EXPENSE_OR_ASSET = List.of("Expense", "Asset");
    private static final List<String> LIABILITY = List.of("Liability");

    private ProcAccounts() { }

    /** Goods received not invoiced, checked. */
    static String grni(ChartOfAccounts chart, ProcurementOptions options) {
        var code = clean(options.goodsReceivedNotInvoicedAccountCode());
        if (code == null) {
            throw ProcErrors.GRNI_ACCOUNT_NOT_SET.toException();
        }
        CHECKS.check(chart, new Wanted(code, LIABILITY));
        return code;
    }

    /** Where the bills of carriers and agents wait: its own account, or the one of goods received. */
    static String landedCost(ChartOfAccounts chart, ProcurementOptions options) {
        var code = clean(options.landedCostAccountCode());
        if (code == null) {
            return grni(chart, options);
        }
        CHECKS.check(chart, new Wanted(code, LIABILITY));
        return code;
    }
}
