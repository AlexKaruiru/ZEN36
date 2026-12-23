package com.zen36.ledger.domain;

import com.zen36.infrastructure.auditing.ApprovableEntity;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.math.RoundingMode;
import java.time.LocalDate;
import java.util.ArrayList;
import java.util.HashSet;
import java.util.List;
import org.hibernate.annotations.SQLRestriction;

/** Monthly amounts per GL account over 1 to 24 months, in base currency and the account's natural direction. Maker-checker ("fin.budget"). */
@Entity
@Table(name = "budgets", schema = "ledger")
@SQLRestriction("is_deleted = false")
public class Budget extends ApprovableEntity {

    public static final String RECORD_TYPE = "fin.budget";
    public static final int MAX_MONTHS = 24;

    /** Planned amounts for one account, one per month. */
    public record LineSpec(String accountCode, List<BigDecimal> amounts) { }

    @Column(name = "code", nullable = false, length = 20)
    private String code;

    @Column(name = "name", nullable = false, length = 200)
    private String name;

    @Column(name = "start_month", nullable = false)
    private LocalDate startMonth;

    @Column(name = "months", nullable = false)
    private int months;

    @OneToMany(mappedBy = "parent", cascade = CascadeType.PERSIST, orphanRemoval = true)
    @OrderBy("accountCode, monthIndex")
    private List<BudgetLine> lines = new ArrayList<>();

    protected Budget() { }

    public static Budget create(String code, String name, LocalDate startMonth, int months, List<LineSpec> lines) {
        var budget = new Budget();
        budget.code = Rules.code(code);
        if (budget.code.length() > 20 || !budget.code.matches("[A-Z0-9][A-Z0-9._-]*")) {
            throw LedgerErrors.BUDGET_CODE_INVALID.toException();
        }
        if (startMonth.getDayOfMonth() != 1 || months < 1 || months > MAX_MONTHS) {
            throw LedgerErrors.BUDGET_PERIOD_INVALID.toException();
        }
        budget.startMonth = startMonth;
        budget.months = months;
        budget.setContent(name, lines, () -> { });
        return budget;
    }

    /** Replaces name and lines. flush: the old lines must go before new ones for the same account and month. */
    public void update(String newName, List<LineSpec> specs, Runnable flush) {
        setContent(newName, specs, flush);
        markEdited();
    }

    public LocalDate endDate() { return startMonth.plusMonths(months).minusDays(1); }

    /** Budgeted amount for an account over the months that start inside [from, to] (from's own month counts). */
    public BigDecimal amountFor(String accountCode, LocalDate from, LocalDate to) {
        var first = from.withDayOfMonth(1);
        return Rules.sum(lines.stream().filter(l -> l.getAccountCode().equals(accountCode)).filter(l -> {
            var month = startMonth.plusMonths(l.getMonthIndex());
            return !month.isBefore(first) && !month.isAfter(to);
        }).toList(), BudgetLine::getAmount);
    }

    /** Spreads a total evenly over the months; the last month takes the rounding rest. */
    public static List<BigDecimal> spread(BigDecimal total, int months, int decimals) {
        var each = total.divide(BigDecimal.valueOf(months), decimals, RoundingMode.DOWN);
        var amounts = new ArrayList<BigDecimal>(java.util.Collections.nCopies(months, each));
        amounts.set(months - 1, total.subtract(each.multiply(BigDecimal.valueOf(months - 1L))));
        return amounts;
    }

    private void setContent(String newName, List<LineSpec> specs, Runnable flush) {
        if (Rules.blank(newName)) {
            throw LedgerErrors.BUDGET_NAME_REQUIRED.toException();
        }
        if (specs.isEmpty()) {
            throw LedgerErrors.BUDGET_NEEDS_LINES.toException();
        }
        var accounts = new HashSet<String>();
        for (var spec : specs) {
            var account = spec.accountCode() == null ? "" : spec.accountCode().trim();
            if (account.isEmpty() || !accounts.add(account)) {
                throw LedgerErrors.budgetLineInvalid(account).toException();
            }
            if (spec.amounts().size() != months || spec.amounts().stream().anyMatch(a -> a == null || a.signum() < 0 || !Rules.fits(a, 4))) {
                throw LedgerErrors.budgetAmountsInvalid(account, months).toException();
            }
        }
        if (!lines.isEmpty()) {
            lines.clear();
            flush.run();
        }
        name = newName.trim();
        for (var spec : specs) {
            for (var i = 0; i < months; i++) {
                if (spec.amounts().get(i).signum() != 0) {
                    lines.add(new BudgetLine(this, spec.accountCode().trim(), i, spec.amounts().get(i)));
                }
            }
        }
    }

    public String getCode() { return code; }
    public String getName() { return name; }
    public LocalDate getStartMonth() { return startMonth; }
    public int getMonths() { return months; }
    public List<BudgetLine> getLines() { return lines; }
}
