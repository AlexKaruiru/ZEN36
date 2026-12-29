package com.zen36.healthcare.domain;

import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.code;
import static com.zen36.sharedkernel.Checks.longer;
import static com.zen36.sharedkernel.Checks.unfit;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.util.ArrayList;
import java.util.Collections;
import java.util.List;

/** A billable service or drug on the price list. Pharmacy services name the inventory item dispensed. */
@Entity
@Table(name = "services", schema = "hms")
public class MedicalService extends AuditableEntity {

    @Column(name = "code", nullable = false, length = 30)
    private String code;

    @Column(name = "name", nullable = false, length = 200)
    private String name;

    @Convert(converter = Department.Column.class)
    @Column(name = "department", nullable = false)
    private Department department;

    @Column(name = "income_account_code", nullable = false, length = 20)
    private String incomeAccountCode;

    @Column(name = "price", nullable = false, precision = 19, scale = 2)
    private BigDecimal price = BigDecimal.ZERO;

    @Column(name = "item_code", length = 30)
    private String itemCode;

    @Column(name = "is_active", nullable = false)
    private boolean isActive = true;

    @OneToMany(mappedBy = "parent", cascade = CascadeType.PERSIST, orphanRemoval = true)
    @OrderBy("payerCode")
    private List<PayerPrice> prices = new ArrayList<>();

    protected MedicalService() { }

    /** What one costs, and what the payer covers of the quantity. */
    public record Terms(BigDecimal unitPrice, BigDecimal payerShare) { }

    public MedicalService(String code, String name, Department department, String incomeAccountCode, BigDecimal price, String itemCode) {
        var wanted = code(code);
        if (HmsErrors.unfitCode(wanted, 30) || department == null || unfit(name, 200) || unfit(incomeAccountCode, 20) || HmsErrors.unfitMoney(price)
            || department == Department.Pharmacy == (clean(itemCode) == null) || longer(clean(itemCode), 30)) {
            throw HmsErrors.invalid("Service: code, name, department, income account and a price (2 decimals); pharmacy services (and only they) name an inventory item.").toException();
        }
        this.code = wanted;
        this.name = name.strip();
        this.department = department;
        this.incomeAccountCode = incomeAccountCode.strip();
        this.price = price;
        this.itemCode = itemCode == null ? null : clean(code(itemCode));
    }

    /** What was charged already stays on the account it was charged to. No account given: it stays as it is. */
    public void change(String newName, BigDecimal newPrice, boolean active, String accountCode) {
        if (unfit(newName, 200) || HmsErrors.unfitMoney(newPrice) || longer(clean(accountCode), 20)) {
            throw HmsErrors.invalid("Service: a name and a price (2 decimals).").toException();
        }
        name = newName.strip();
        price = newPrice;
        isActive = active;
        incomeAccountCode = clean(accountCode) == null ? incomeAccountCode : clean(accountCode);
    }

    /** A payer's own rate, or that it does not cover the service (the patient pays the cash price). Neither: the payer's rate goes. */
    public void setPayerPrice(String payerCode, BigDecimal rate, boolean excluded) {
        if (rate == null && !excluded) {
            prices.removeIf(p -> p.getPayerCode().equals(payerCode));
            return;
        }
        if (rate != null && (excluded || HmsErrors.unfitMoney(rate))) {
            throw HmsErrors.invalid("Payer price: either a price (2 decimals) or excluded.").toException();
        }
        var own = priceOf(payerCode);
        if (own == null) {
            own = new PayerPrice(this, payerCode);
            prices.add(own);
        }
        own.set(rate, excluded);
    }

    /** Null without a rate of its own. */
    private PayerPrice priceOf(String payerCode) { return prices.stream().filter(p -> p.getPayerCode().equals(payerCode)).findFirst().orElse(null); }

    /** The payer covers its own rate (or the cash price), nothing if excluded, less the co-pay. */
    public Terms termsFor(Payer payer, BigDecimal quantity) {
        var own = priceOf(payer.getCode());
        var unit = own == null || own.getPrice() == null ? price : own.getPrice();
        if (payer.isCash() || own != null && own.isExcluded()) {
            return new Terms(unit, BigDecimal.ZERO);
        }
        var amount = HmsErrors.cents(quantity.multiply(unit));
        return new Terms(unit, amount.subtract(HmsErrors.cents(amount.multiply(payer.getCoPayPercent()).movePointLeft(2))));
    }

    public List<PayerPrice> getPrices() { return Collections.unmodifiableList(prices); }

    public String getCode() { return code; }

    public String getName() { return name; }

    public Department getDepartment() { return department; }

    public String getIncomeAccountCode() { return incomeAccountCode; }

    public BigDecimal getPrice() { return price; }

    public String getItemCode() { return itemCode; }

    public boolean isActive() { return isActive; }
}
