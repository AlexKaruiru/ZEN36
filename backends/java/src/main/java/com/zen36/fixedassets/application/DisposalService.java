package com.zen36.fixedassets.application;


import static com.zen36.sharedkernel.Checks.orZero;

import com.zen36.fixedassets.application.FaSupport.Wanted;
import com.zen36.fixedassets.application.FixedAssetDtos.*;
import com.zen36.fixedassets.domain.*;
import com.zen36.infrastructure.persistence.Store;
import java.util.List;
import java.util.UUID;
import java.util.function.BiConsumer;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** Sales and write-offs of assets: create, approve, post. */
@Service
@Transactional
public class DisposalService {

    private final Store store;
    private final FaSupport support;

    DisposalService(Store store, FaSupport support) {
        this.store = store;
        this.support = support;
    }

    @Transactional(readOnly = true)
    public List<DisposalDto> list() {
        return store.top(AssetDisposal.class, Store.LIST_LIMIT, "select d from AssetDisposal d order by d.number desc").stream().map(DisposalDto::of).toList();
    }

    @Transactional(readOnly = true)
    public DisposalDto get(UUID id) { return DisposalDto.of(found(store.find(AssetDisposal.class, id), id)); }

    public DisposalDto create(CreateDisposalRequest r) {
        var proceeds = orZero(r.proceeds());
        if (proceeds.signum() > 0 && r.proceedsAccountCode() != null && !r.proceedsAccountCode().isBlank()) {
            support.checkAccounts(new Wanted(r.proceedsAccountCode(), FaSupport.ASSET));
        }
        var asset = support.assetForChange(r.assetId());
        if (support.anyOpen(AssetDisposal.class, asset.getId())) {
            throw FaErrors.disposalOpen(asset.getNumber()).toException();
        }
        if (support.anyOpen(AssetAdjustment.class, asset.getId())) {
            throw FaErrors.adjustmentOpen(asset.getNumber()).toException();
        }
        var disposal = AssetDisposal.create(support.nextNumber("disposal", "DSP"), asset, r.disposalDate(), proceeds, r.proceedsAccountCode(), r.reason(), support.decimals());
        support.save(disposal, AssetDisposal.RECORD_TYPE);
        post(disposal, asset);
        return DisposalDto.of(disposal);
    }

    public DisposalDto approve(UUID id, ApprovalDecisionRequest decision) {
        return change(id, (disposal, asset) -> {
            FaSupport.approve(disposal, decision);
            post(disposal, asset);
        });
    }

    public DisposalDto reject(UUID id, ApprovalDecisionRequest decision) { return change(id, (disposal, asset) -> FaSupport.reject(disposal, decision)); }

    /** Again, after the ledger refused it. */
    public DisposalDto post(UUID id) {
        return change(id, (disposal, asset) -> {
            FaSupport.checkReadyToPost(disposal);
            post(disposal, asset);
        });
    }

    private void post(AssetDisposal disposal, FixedAsset asset) {
        support.postIfApproved(disposal, AssetDisposal.RECORD_TYPE, disposal.getDisposalDate(), "Disposal of " + asset.getNumber() + " " + asset.getName(), disposal.journalLines(asset), () -> disposal.applyTo(asset));
    }

    private DisposalDto change(UUID id, BiConsumer<AssetDisposal, FixedAsset> work) {
        var disposal = found(store.lock(AssetDisposal.class, id), id);
        work.accept(disposal, support.lockAsset(disposal.getAssetId()));
        store.flush();
        return DisposalDto.of(disposal);
    }

    private static AssetDisposal found(AssetDisposal disposal, UUID id) {
        if (disposal == null) {
            throw FaErrors.disposalNotFound(id).toException();
        }
        return disposal;
    }
}
