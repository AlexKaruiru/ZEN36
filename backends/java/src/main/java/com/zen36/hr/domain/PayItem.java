package com.zen36.hr.domain;

import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.longer;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.time.LocalDate;
import java.util.ArrayList;
import java.util.Comparator;
import java.util.List;

/**
 * A pay item definition. Statutory rules (tax bands, pension and health rates, caps, reliefs) are rate versions with dates, never code, so one build
 * serves several countries and a rate change is just a new version.
 */
@Entity
@Table(name = "pay_items", schema = "hr")
public class PayItem extends AuditableEntity {

    @Column(name = "code", nullable = false, length = 20)
    private String code;

    @Column(name = "name", nullable = false, length = 200)
    private String name;

    @Enumerated(EnumType.STRING)
    @Column(name = "kind", nullable = false, length = 20)
    private PayItemKind kind;

    @Enumerated(EnumType.STRING)
    @Column(name = "method", nullable = false, length = 20)
    private PayMethod method;

    @Enumerated(EnumType.STRING)
    @Column(name = "basis", nullable = false, length = 20)
    private PayBasis basis;

    /** Earnings: counts toward taxable pay. */
    @Column(name = "taxable", nullable = false)
    private boolean taxable;

    /** Deductions: taken before tax (e.g. pension), so it lowers taxable pay. */
    @Column(name = "reduces_taxable", nullable = false)
    private boolean reducesTaxable;

    /** Statutory items apply to every employee without assigning them. */
    @Column(name = "applies_to_all", nullable = false)
    private boolean appliesToAll;

    /** Fixed earnings: less for days not paid, as the basic salary (a house allowance; not a one-off bonus). */
    @Column(name = "by_days_paid", nullable = false)
    private boolean byDaysPaid;

    /** Order within the same basis step (lower first). */
    @Column(name = "sequence", nullable = false)
    private int sequence;

    @Column(name = "expense_account_code", length = 20)
    private String expenseAccountCode;

    @Column(name = "liability_account_code", length = 20)
    private String liabilityAccountCode;

    /** Goes on the return of this tax; null for everything else. */
    @Enumerated(EnumType.STRING)
    @Column(name = "tax", length = 20)
    private PayrollTax tax;

    @Column(name = "is_active", nullable = false)
    private boolean isActive = true;

    @OneToMany(mappedBy = "parent", cascade = CascadeType.PERSIST, orphanRemoval = true)
    @OrderBy("effectiveFrom")
    private List<PayItemRate> rates = new ArrayList<>();

    protected PayItem() { }

    /** How an item is worked out; this never changes, it needs a new item. */
    public record Rule(PayItemKind kind, PayMethod method, PayBasis basis, boolean taxable, boolean reducesTaxable, boolean appliesToAll) { }

    public static PayItem create(String code, String name, Rule rule, int sequence, String expenseAccount, String liabilityAccount, boolean byDaysPaid, PayrollTax tax) {
        var item = new PayItem();
        item.code = HrErrors.checkedCode(code);
        item.name = HrErrors.text(name, 200, HrErrors.CODE_INVALID);
        item.kind = rule.kind();
        item.method = rule.method();
        item.basis = rule.basis();
        item.taxable = rule.taxable();
        item.reducesTaxable = rule.reducesTaxable();
        item.appliesToAll = rule.appliesToAll();
        item.expenseAccountCode = clean(expenseAccount);
        item.liabilityAccountCode = clean(liabilityAccount);
        if (!item.isSetUpRight()) {
            throw HrErrors.PAY_ITEM_SETUP_INVALID.toException();
        }
        item.sequence = sequence;
        item.setUse(byDaysPaid, tax);
        return item;
    }

    private boolean isSetUpRight() {
        var expense = expenseAccountCode != null;
        var liability = liabilityAccountCode != null;
        var valid = switch (kind) {
            case Earning -> (method == PayMethod.Fixed || method == PayMethod.Percent) && basis == PayBasis.Basic && !reducesTaxable && expense && !liability;
            case Deduction -> !taxable && !expense && liability;
            case EmployerCost -> !taxable && !reducesTaxable && expense && liability;
        };
        return valid && !(reducesTaxable && basis == PayBasis.Taxable) && !(appliesToAll && method == PayMethod.Fixed) && !longer(expenseAccountCode, 20) && !longer(liabilityAccountCode, 20);
    }

    private void setUse(boolean byDaysPaid, PayrollTax tax) {
        if (!taxFits(tax)) {
            throw HrErrors.PAYROLL_TAX_INVALID.toException();
        }
        if (byDaysPaid && (kind != PayItemKind.Earning || method != PayMethod.Fixed)) {
            throw HrErrors.BY_DAYS_PAID_INVALID.toException();
        }
        this.byDaysPaid = byDaysPaid;
        this.tax = tax;
    }

    /** Income tax and health are the employee's alone, the training levy the employer's; income tax goes by bands. */
    private boolean taxFits(PayrollTax tax) {
        return switch (tax) {
            case null -> true;
            case IncomeTax -> kind == PayItemKind.Deduction && method == PayMethod.Bands;
            case Health -> kind == PayItemKind.Deduction;
            case TrainingLevy -> kind == PayItemKind.EmployerCost;
            case Pension, HousingLevy -> kind != PayItemKind.Earning;
        };
    }

    /** Name, order and accounts, from the next run on; an account cannot be left out or added. */
    public void update(String name, int sequence, String expenseAccount, String liabilityAccount, boolean byDaysPaid, PayrollTax tax) {
        setUse(byDaysPaid, tax);
        this.name = HrErrors.text(name, 200, HrErrors.CODE_INVALID);
        var expense = HrErrors.optional(expenseAccount, 20, HrErrors.PAY_ITEM_SETUP_INVALID);
        var liability = HrErrors.optional(liabilityAccount, 20, HrErrors.PAY_ITEM_SETUP_INVALID);
        if ((expense == null) != (expenseAccountCode == null) || (liability == null) != (liabilityAccountCode == null)) {
            throw HrErrors.PAY_ITEM_SETUP_INVALID.toException();
        }
        this.sequence = sequence;
        expenseAccountCode = expense;
        liabilityAccountCode = liability;
    }

    /** Adds a rate version. Fixed items have no rates. */
    public void addRate(LocalDate effectiveFrom, PayItemRate.Terms terms) {
        if (rates.stream().anyMatch(r -> r.getEffectiveFrom().equals(effectiveFrom))) {
            throw HrErrors.rateExists(code, effectiveFrom).toException();
        }
        if (!terms.fit(method)) {
            throw HrErrors.RATE_INVALID.toException();
        }
        rates.add(new PayItemRate(this, effectiveFrom, terms));
    }

    /** The version in force on a date: the latest one starting on or before it; null when there is none. */
    public PayItemRate rateOn(LocalDate date) {
        return rates.stream().filter(r -> !r.getEffectiveFrom().isAfter(date)).max(Comparator.comparing(PayItemRate::getEffectiveFrom)).orElse(null);
    }

    public void setActive(boolean active) { isActive = active; }

    public List<PayItemRate> getRates() { return rates; }

    public String getCode() { return code; }

    public String getName() { return name; }

    public PayItemKind getKind() { return kind; }

    public PayMethod getMethod() { return method; }

    public PayBasis getBasis() { return basis; }

    public boolean isTaxable() { return taxable; }

    public boolean isReducesTaxable() { return reducesTaxable; }

    public boolean isAppliesToAll() { return appliesToAll; }

    public boolean isByDaysPaid() { return byDaysPaid; }

    public int getSequence() { return sequence; }

    public String getExpenseAccountCode() { return expenseAccountCode; }

    public String getLiabilityAccountCode() { return liabilityAccountCode; }

    public PayrollTax getTax() { return tax; }

    public boolean isActive() { return isActive; }
}
