package com.zen36.fixedassets.application;


import com.zen36.fixedassets.application.FaSupport.Wanted;
import com.zen36.fixedassets.application.FixedAssetDtos.*;
import com.zen36.fixedassets.domain.AssetCategory;
import com.zen36.fixedassets.domain.FaErrors;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.ledger.contracts.ChartOfAccounts;
import com.zen36.sharedkernel.Checks;
import java.util.List;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

@Service
@Transactional
public class AssetCategoryService {

    private final Store store;
    private final FaSupport support;
    private final ChartOfAccounts chart;

    AssetCategoryService(Store store, FaSupport support, ChartOfAccounts chart) {
        this.store = store;
        this.support = support;
        this.chart = chart;
    }

    /** Active GL accounts, names only: for users who may not see the ledger. */
    @Transactional(readOnly = true)
    public List<AssetAccountDto> accounts() { return chart.activeAccounts().stream().map(a -> new AssetAccountDto(a.code(), a.name(), a.type())).toList(); }

    @Transactional(readOnly = true)
    public List<AssetCategoryDto> list() { return store.list(AssetCategory.class, "select c from AssetCategory c order by c.code").stream().map(AssetCategoryDto::of).toList(); }

    @Transactional(readOnly = true)
    public AssetCategoryDto get(String code) { return AssetCategoryDto.of(find(store, code)); }

    public AssetCategoryDto create(CreateAssetCategoryRequest r) {
        var category = AssetCategory.create(r.code(), r.name(), r.method(), r.usefulLifeMonths(), r.annualRatePercent(), r.assetAccountCode(), r.accumulatedDepreciationAccountCode(),
            r.depreciationExpenseAccountCode(), r.disposalAccountCode());
        var taken = FaErrors.categoryCodeTaken(category.getCode());
        if (store.byCode(AssetCategory.class, category.getCode()) != null) {
            throw taken.toException();
        }
        checkAccounts(category);
        store.add(category);
        store.flushOr(taken);
        return AssetCategoryDto.of(category);
    }

    public AssetCategoryDto update(String code, UpdateAssetCategoryRequest r) {
        var category = find(store, code);
        category.update(r.name(), r.method(), r.usefulLifeMonths(), r.annualRatePercent(), r.assetAccountCode(), r.accumulatedDepreciationAccountCode(), r.depreciationExpenseAccountCode(),
            r.disposalAccountCode());
        checkAccounts(category);
        return AssetCategoryDto.of(category);
    }

    public AssetCategoryDto setActive(String code, boolean active) {
        var category = find(store, code);
        category.setActive(active);
        return AssetCategoryDto.of(category);
    }

    static AssetCategory find(Store store, String code) {
        var category = store.byCode(AssetCategory.class, Checks.code(code));
        if (category == null) {
            throw FaErrors.categoryNotFound(code).toException();
        }
        return category;
    }

    private void checkAccounts(AssetCategory c) {
        support.checkAccounts(new Wanted(c.getAssetAccountCode(), FaSupport.ASSET), new Wanted(c.getAccumulatedDepreciationAccountCode(), FaSupport.ASSET),
            new Wanted(c.getDepreciationExpenseAccountCode(), FaSupport.EXPENSE), new Wanted(c.getDisposalAccountCode(), FaSupport.INCOME_OR_EXPENSE));
    }
}
