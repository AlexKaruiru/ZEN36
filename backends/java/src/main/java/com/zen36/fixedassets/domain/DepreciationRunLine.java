package com.zen36.fixedassets.domain;


import com.zen36.sharedkernel.Ids;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.util.UUID;

/** What one asset is charged in a run; never changes once saved. */
@Entity
@Table(name = "depreciation_run_lines", schema = "fa")
public class DepreciationRunLine {

    @Id
    @Column(name = "id", nullable = false)
    private UUID id = Ids.newId();

    @ManyToOne(optional = false, fetch = FetchType.LAZY)
    @JoinColumn(name = "run_id", nullable = false)
    private DepreciationRun run;

    @Column(name = "asset_id", nullable = false)
    private UUID assetId;

    @Column(name = "asset_number", nullable = false, length = 20)
    private String assetNumber;

    @Column(name = "expense_account_code", nullable = false, length = 20)
    private String expenseAccountCode;

    @Column(name = "accumulated_account_code", nullable = false, length = 20)
    private String accumulatedAccountCode;

    @Column(name = "amount", nullable = false, precision = 19, scale = 4)
    private BigDecimal amount;

    protected DepreciationRunLine() { }

    DepreciationRunLine(DepreciationRun run, FixedAsset asset, BigDecimal amount) {
        this.run = run;
        assetId = asset.getId();
        assetNumber = asset.getNumber();
        expenseAccountCode = asset.getDepreciationExpenseAccountCode();
        accumulatedAccountCode = asset.getAccumulatedDepreciationAccountCode();
        this.amount = amount;
    }

    public UUID getAssetId() { return assetId; }

    public String getAssetNumber() { return assetNumber; }

    public String getExpenseAccountCode() { return expenseAccountCode; }

    public String getAccumulatedAccountCode() { return accumulatedAccountCode; }

    public BigDecimal getAmount() { return amount; }
}
