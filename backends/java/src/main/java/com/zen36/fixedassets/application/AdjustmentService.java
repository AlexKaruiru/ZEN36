package com.zen36.fixedassets.application;


import com.zen36.fixedassets.application.FaSupport.Wanted;
import com.zen36.fixedassets.application.FixedAssetDtos.*;
import com.zen36.fixedassets.domain.*;
import com.zen36.infrastructure.persistence.Store;
import java.util.List;
import java.util.UUID;
import java.util.function.BiConsumer;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** Additions, revaluations and impairments of posted assets: create, approve, post. */
@Service
@Transactional
public class AdjustmentService {

    private final Store store;
    private final FaSupport support;

    AdjustmentService(Store store, FaSupport support) {
        this.store = store;
        this.support = support;
    }

    /** assetId null = of every asset. */
    @Transactional(readOnly = true)
    public List<AdjustmentDto> list(UUID assetId) {
        return store.top(AssetAdjustment.class, Store.LIST_LIMIT, "select a from AssetAdjustment a where (?1 is null or a.assetId = ?1) order by a.number desc", assetId).stream()
            .map(AdjustmentDto::of).toList();
    }

    @Transactional(readOnly = true)
    public AdjustmentDto get(UUID id) { return AdjustmentDto.of(found(store.find(AssetAdjustment.class, id), id)); }

    public AdjustmentDto create(CreateAdjustmentRequest r) {
        support.checkAccounts(new Wanted(r.contraAccountCode(), switch (r.kind()) {
            case Addition -> FaSupport.FUNDING;
            case Revaluation -> FaSupport.EQUITY;
            case Impairment -> FaSupport.EXPENSE;
        }));
        var asset = support.assetForChange(r.assetId());
        if (support.anyOpen(AssetAdjustment.class, asset.getId())) {
            throw FaErrors.adjustmentOpen(asset.getNumber()).toException();
        }
        if (support.anyOpen(AssetDisposal.class, asset.getId())) {
            throw FaErrors.disposalOpen(asset.getNumber()).toException();
        }
        var adjustment = AssetAdjustment.create(support.nextNumber("adjustment", "ADJ"), asset, r.kind(), r.date(), r.amount(), r.contraAccountCode(), r.reason(), support.decimals());
        support.save(adjustment, AssetAdjustment.RECORD_TYPE);
        post(adjustment, asset);
        return AdjustmentDto.of(adjustment);
    }

    public AdjustmentDto approve(UUID id, ApprovalDecisionRequest decision) {
        return change(id, (adjustment, asset) -> {
            FaSupport.approve(adjustment, decision);
            post(adjustment, asset);
        });
    }

    public AdjustmentDto reject(UUID id, ApprovalDecisionRequest decision) { return change(id, (adjustment, asset) -> FaSupport.reject(adjustment, decision)); }

    /** Again, after the ledger refused it. */
    public AdjustmentDto post(UUID id) {
        return change(id, (adjustment, asset) -> {
            FaSupport.checkReadyToPost(adjustment);
            post(adjustment, asset);
        });
    }

    private void post(AssetAdjustment adjustment, FixedAsset asset) {
        support.postIfApproved(adjustment, AssetAdjustment.RECORD_TYPE, adjustment.getDate(), adjustment.getKind() + " of " + asset.getNumber() + " " + asset.getName(), adjustment.journalLines(asset), () -> adjustment.applyTo(asset));
    }

    private AdjustmentDto change(UUID id, BiConsumer<AssetAdjustment, FixedAsset> work) {
        var adjustment = found(store.lock(AssetAdjustment.class, id), id);
        work.accept(adjustment, support.lockAsset(adjustment.getAssetId()));
        store.flush();
        return AdjustmentDto.of(adjustment);
    }

    private static AssetAdjustment found(AssetAdjustment adjustment, UUID id) {
        if (adjustment == null) {
            throw FaErrors.adjustmentNotFound(id).toException();
        }
        return adjustment;
    }
}
