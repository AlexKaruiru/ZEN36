package com.zen36.ledger.contracts;

import com.zen36.ledger.contracts.ChartOfAccounts.AccountInfo;
import com.zen36.sharedkernel.Error;
import java.util.Arrays;
import java.util.List;
import java.util.function.BiFunction;
import java.util.function.Function;
import java.util.stream.Collectors;

/**
 * Are these account codes fit for what another module wants them for? The errors are that module's own.
 *
 * @param wrongType given the code and the types it may have
 */
public record AccountChecks(Function<String, Error> notFound, Function<String, Error> inactive, BiFunction<String, String, Error> wrongType) {

    /** An account and the types it may have. */
    public record Wanted(String code, List<String> types) { }

    /** Each code must exist in the chart of accounts, be active and be one of the allowed types. */
    public void check(ChartOfAccounts chart, Wanted... wanted) {
        var found = chart.accounts(Arrays.stream(wanted).map(w -> w.code().trim()).distinct().toList()).stream().collect(Collectors.toMap(AccountInfo::code, a -> a));
        for (var w : wanted) {
            var account = found.get(w.code().trim());
            if (account == null) {
                throw notFound.apply(w.code()).toException();
            }
            if (!account.isActive()) {
                throw inactive.apply(w.code()).toException();
            }
            if (!w.types().contains(account.type())) {
                throw wrongType.apply(w.code(), String.join(" or ", w.types())).toException();
            }
        }
    }
}
