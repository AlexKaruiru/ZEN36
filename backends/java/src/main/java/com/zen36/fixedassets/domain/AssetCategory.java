package com.zen36.fixedassets.domain;


import static com.zen36.sharedkernel.Checks.unfit;

import com.zen36.infrastructure.auditing.AuditableEntity;
import com.zen36.sharedkernel.Checks;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.util.regex.Pattern;

/**
 * Defaults for a class of assets (vehicles, computers...). An asset copies the method, terms and accounts when it is created, so changing a
 * category later never changes assets already registered. Asset account: debited on acquisition. Accumulated account: credited by depreciation.
 * Expense account: debited by depreciation. Disposal account (Income or Expense): the gain or loss on disposal.
 */
@Entity
@Table(name = "asset_categories", schema = "fa")
public class AssetCategory extends AuditableEntity {

    public static final int CODE_MAX_LENGTH = 20;
    private static final Pattern CODE = Pattern.compile("^[A-Z0-9][A-Z0-9._-]*$");

    @Column(name = "code", nullable = false, length = 20)
    private String code;

    @Column(name = "name", nullable = false, length = 200)
    private String name;

    @Enumerated(EnumType.STRING)
    @Column(name = "method", nullable = false, length = 20)
    private DepreciationMethod method;

    @Column(name = "useful_life_months")
    private Integer usefulLifeMonths;

    @Column(name = "annual_rate_percent", precision = 7, scale = 4)
    private BigDecimal annualRatePercent;

    @Column(name = "asset_account_code", nullable = false, length = 20)
    private String assetAccountCode;

    @Column(name = "accumulated_depreciation_account_code", nullable = false, length = 20)
    private String accumulatedDepreciationAccountCode;

    @Column(name = "depreciation_expense_account_code", nullable = false, length = 20)
    private String depreciationExpenseAccountCode;

    @Column(name = "disposal_account_code", nullable = false, length = 20)
    private String disposalAccountCode;

    @Column(name = "is_active", nullable = false)
    private boolean isActive = true;

    protected AssetCategory() { }

    public static AssetCategory create(String code, String name, DepreciationMethod method, Integer usefulLifeMonths, BigDecimal annualRatePercent,
                                       String assetAccount, String accumulatedAccount, String expenseAccount, String disposalAccount) {
        var category = new AssetCategory();
        category.code = Checks.code(code);
        if (category.code.length() > CODE_MAX_LENGTH || !CODE.matcher(category.code).matches()) {
            throw FaErrors.CATEGORY_CODE_INVALID.toException();
        }
        category.update(name, method, usefulLifeMonths, annualRatePercent, assetAccount, accumulatedAccount, expenseAccount, disposalAccount);
        return category;
    }

    public void update(String name, DepreciationMethod method, Integer usefulLifeMonths, BigDecimal annualRatePercent,
                       String assetAccount, String accumulatedAccount, String expenseAccount, String disposalAccount) {
        if (unfit(name, 200)) {
            throw FaErrors.NAME_REQUIRED.toException();
        }
        checkTerms(method, usefulLifeMonths, annualRatePercent);
        if (unfit(assetAccount, 20) || unfit(accumulatedAccount, 20) || unfit(expenseAccount, 20) || unfit(disposalAccount, 20)) {
            throw FaErrors.ACCOUNTS_REQUIRED.toException();
        }
        this.name = name.trim();
        this.method = method;
        this.usefulLifeMonths = method == DepreciationMethod.StraightLine ? usefulLifeMonths : null;
        this.annualRatePercent = method == DepreciationMethod.ReducingBalance ? annualRatePercent : null;
        assetAccountCode = assetAccount.trim();
        accumulatedDepreciationAccountCode = accumulatedAccount.trim();
        depreciationExpenseAccountCode = expenseAccount.trim();
        disposalAccountCode = disposalAccount.trim();
    }

    private static void checkTerms(DepreciationMethod method, Integer life, BigDecimal rate) {
        var fine = method == DepreciationMethod.StraightLine ? life != null && life >= 1 && life <= 1200
            : method == DepreciationMethod.ReducingBalance && rate != null && rate.signum() > 0 && rate.compareTo(BigDecimal.valueOf(100)) <= 0 && Checks.fits(rate, 4);
        if (!fine) {
            throw FaErrors.METHOD_TERMS_INVALID.toException();
        }
    }

    public void setActive(boolean active) {
        if (isActive == active) {
            throw FaErrors.categoryAlreadyInState(code, active).toException();
        }
        isActive = active;
    }

    public String getCode() { return code; }

    public String getName() { return name; }

    public DepreciationMethod getMethod() { return method; }

    public Integer getUsefulLifeMonths() { return usefulLifeMonths; }

    public BigDecimal getAnnualRatePercent() { return annualRatePercent; }

    public String getAssetAccountCode() { return assetAccountCode; }

    public String getAccumulatedDepreciationAccountCode() { return accumulatedDepreciationAccountCode; }

    public String getDepreciationExpenseAccountCode() { return depreciationExpenseAccountCode; }

    public String getDisposalAccountCode() { return disposalAccountCode; }

    public boolean isActive() { return isActive; }
}
