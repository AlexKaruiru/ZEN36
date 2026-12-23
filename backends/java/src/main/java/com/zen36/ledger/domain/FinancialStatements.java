package com.zen36.ledger.domain;

import java.math.BigDecimal;
import java.util.ArrayList;
import java.util.Comparator;
import java.util.List;

/** Builds statements from account balances; pure, the service loads the balances. Same rules as in .NET. */
public final class FinancialStatements {

    private FinancialStatements() { }

    /** Source module stamped on year-end closing journals, so the profit and loss can leave them out. */
    public static final String YEAR_END_SOURCE = "fin.year_end";

    /** Debit and credit totals of one account over a date range. */
    public record AccountBalance(String code, String name, AccountType type, BigDecimal debit, BigDecimal credit) {
        public BigDecimal net() { return debit.subtract(credit); }

        public BigDecimal natural() { return FinancialStatements.natural(type, debit, credit); }
    }

    public record Section(List<AccountBalance> accounts, BigDecimal total) { }

    public record ProfitAndLoss(Section income, Section expenses, BigDecimal netProfit) { }

    /** currentEarnings: income - expense not closed yet. difference: 0 unless the ledger is out of balance. */
    public record BalanceSheet(Section assets, Section liabilities, Section equity, BigDecimal currentEarnings, BigDecimal difference) { }

    public record ClosingLine(String accountCode, BigDecimal debit, BigDecimal credit) { }

    /** Positive in the account's normal direction: assets and expenses debit - credit, the others credit - debit. */
    public static BigDecimal natural(AccountType type, BigDecimal debit, BigDecimal credit) {
        return type == AccountType.Asset || type == AccountType.Expense ? debit.subtract(credit) : credit.subtract(debit);
    }

    public static ProfitAndLoss profitAndLoss(List<AccountBalance> balances) {
        var income = section(balances, AccountType.Income);
        var expenses = section(balances, AccountType.Expense);
        return new ProfitAndLoss(income, expenses, income.total().subtract(expenses.total()));
    }

    /** balances: all-time up to the report date. */
    public static BalanceSheet balanceSheet(List<AccountBalance> balances) {
        var assets = section(balances, AccountType.Asset);
        var liabilities = section(balances, AccountType.Liability);
        var equity = section(balances, AccountType.Equity);
        var earnings = profitAndLoss(balances).netProfit();
        return new BalanceSheet(assets, liabilities, equity, earnings, assets.total().subtract(liabilities.total()).subtract(equity.total()).subtract(earnings));
    }

    /** Zeroes every income and expense balance and puts the net into retained earnings (earlier closes are netted out). */
    public static List<ClosingLine> yearEndClosing(List<AccountBalance> balances, String retainedEarningsAccount) {
        var lines = new ArrayList<ClosingLine>();
        var total = BigDecimal.ZERO;
        for (var b : balances.stream().filter(b -> b.type() == AccountType.Income || b.type() == AccountType.Expense).filter(b -> b.net().signum() != 0)
            .sorted(Comparator.comparing(AccountBalance::code)).toList()) {
            lines.add(oneSided(b.code(), b.net().negate()));
            total = total.add(b.net());
        }
        if (lines.isEmpty()) {
            throw LedgerErrors.YEAR_END_NOTHING_TO_CLOSE.toException();
        }
        if (total.signum() != 0) {
            lines.add(oneSided(retainedEarningsAccount, total)); // above 0: a loss, so retained earnings is debited
        }
        return lines;
    }

    private static ClosingLine oneSided(String account, BigDecimal net) {
        return net.signum() > 0 ? new ClosingLine(account, net, BigDecimal.ZERO) : new ClosingLine(account, BigDecimal.ZERO, net.negate());
    }

    private static Section section(List<AccountBalance> all, AccountType type) {
        var accounts = all.stream().filter(b -> b.type() == type && b.net().signum() != 0).sorted(Comparator.comparing(AccountBalance::code)).toList();
        return new Section(accounts, Rules.sum(accounts, AccountBalance::natural));
    }
}
