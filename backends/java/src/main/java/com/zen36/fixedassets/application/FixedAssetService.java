package com.zen36.fixedassets.application;


import com.zen36.fixedassets.application.FaSupport.Wanted;
import com.zen36.fixedassets.application.FixedAssetDtos.*;
import com.zen36.fixedassets.domain.AssetTransfer;
import com.zen36.fixedassets.domain.FaErrors;
import com.zen36.fixedassets.domain.FixedAsset;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.sharedkernel.Checks;
import java.time.LocalDate;
import java.time.ZoneOffset;
import java.util.List;
import java.util.Objects;
import java.util.UUID;
import java.util.function.Consumer;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

@Service
@Transactional
public class FixedAssetService {

    private final Store store;
    private final FaSupport support;

    FixedAssetService(Store store, FaSupport support) {
        this.store = store;
        this.support = support;
    }

    @Transactional(readOnly = true)
    public List<AssetDto> list(String category, boolean includeDisposed) {
        return store.list(FixedAsset.class, "select a from FixedAsset a where (?1 is null or a.categoryCode = ?1) and (?2 = true or a.disposedOn is null) order by a.number",
            category == null || category.isBlank() ? null : Checks.code(category), includeDisposed).stream().map(AssetDto::of).toList();
    }

    @Transactional(readOnly = true)
    public AssetDto get(UUID id) { return AssetDto.of(find(id)); }

    /** What is still to be depreciated, month by month; at most 600 months. */
    @Transactional(readOnly = true)
    public List<ScheduleRowDto> schedule(UUID id, int months) {
        var asset = find(id);
        return asset.project(asset.nextMonth().plusMonths(Math.clamp(months, 1, 600) - 1), support.decimals()).stream().map(ScheduleRowDto::of).toList();
    }

    public AssetDto create(CreateAssetRequest r) {
        var category = AssetCategoryService.find(store, r.categoryCode());
        support.checkAccounts(new Wanted(r.terms().fundingAccountCode(), FaSupport.FUNDING));
        var asset = FixedAsset.create(support.nextNumber("asset", "FA"), category, r.name(), r.description(), r.location(), r.serialNumber(), r.terms().toTerms(), support.decimals());
        return saveAndPost(asset);
    }

    public AssetDto correct(UUID id, AssetTermsRequest r) {
        support.checkAccounts(new Wanted(r.fundingAccountCode(), FaSupport.FUNDING));
        var asset = support.lockAsset(id);
        asset.correct(r.toTerms(), support.decimals());
        return saveAndPost(asset);
    }

    public AssetDto updateDetails(UUID id, UpdateAssetDetailsRequest r) {
        return change(id, asset -> {
            if (asset.isDisposed()) {
                throw FaErrors.assetNotInService(asset.getNumber()).toException();
            }
            var from = asset.getLocation();
            asset.updateDetails(r.name(), r.description(), r.location(), r.serialNumber());
            if (!Objects.equals(asset.getLocation(), from)) {
                store.add(new AssetTransfer(asset, from, LocalDate.now(ZoneOffset.UTC), "Location changed with the asset details."));
            }
        });
    }

    public AssetDto approve(UUID id, ApprovalDecisionRequest decision) {
        return change(id, asset -> {
            FaSupport.approve(asset, decision);
            post(asset);
        });
    }

    public AssetDto reject(UUID id, ApprovalDecisionRequest decision) { return change(id, asset -> FaSupport.reject(asset, decision)); }

    /** Again, after the ledger refused it. */
    public AssetDto post(UUID id) {
        return change(id, asset -> {
            FaSupport.checkReadyToPost(asset);
            post(asset);
        });
    }

    /** Moves the asset to another location and keeps the history. No approval and no journal: the value does not change. */
    public AssetDto transfer(UUID id, TransferAssetRequest r) {
        return change(id, asset -> {
            if (r.reason() != null && r.reason().trim().length() > 200) {
                throw FaErrors.transferInvalid(asset.getNumber()).toException();
            }
            store.add(new AssetTransfer(asset, asset.moveTo(r.toLocation()), r.date(), r.reason()));
        });
    }

    @Transactional(readOnly = true)
    public List<AssetTransferDto> transfers(UUID id) {
        find(id);
        return store.list(AssetTransfer.class, "select t from AssetTransfer t where t.assetId = ?1 order by t.date, t.id", id).stream().map(AssetTransferDto::of).toList();
    }

    private AssetDto saveAndPost(FixedAsset asset) {
        support.save(asset, FixedAsset.RECORD_TYPE);
        post(asset);
        return AssetDto.of(asset);
    }

    private void post(FixedAsset asset) {
        support.postIfApproved(asset, FixedAsset.RECORD_TYPE, asset.getAcquisitionDate(), "Acquisition " + asset.getNumber() + " " + asset.getName(), asset.acquisitionLines(), () -> { });
    }

    private AssetDto change(UUID id, Consumer<FixedAsset> work) {
        var asset = support.lockAsset(id);
        work.accept(asset);
        store.flush();
        return AssetDto.of(asset);
    }

    private FixedAsset find(UUID id) {
        var asset = store.find(FixedAsset.class, id);
        if (asset == null) {
            throw FaErrors.assetNotFound(id).toException();
        }
        return asset;
    }
}
