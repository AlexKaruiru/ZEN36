package com.zen36.fixedassets.application;


import com.zen36.fixedassets.application.FixedAssetDtos.*;
import com.zen36.fixedassets.domain.*;
import com.zen36.infrastructure.auditing.ApprovalStatus;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.sharedkernel.BusinessTime;
import com.zen36.sharedkernel.Checks;
import java.time.LocalDate;
import java.util.List;
import java.util.UUID;
import java.util.function.Consumer;
import java.util.function.Function;
import java.util.stream.Collectors;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** Monthly depreciation for every asset in service. */
@Service
@Transactional
public class DepreciationService {

    /** Posted, not disposed, depreciation started by the month. */
    private static final String IN_SERVICE = "select a from FixedAsset a where a.journalId is not null and a.disposedOn is null and a.depreciationStartMonth <= ?1 order by a.id";

    private final Store store;
    private final FaSupport support;

    DepreciationService(Store store, FaSupport support) {
        this.store = store;
        this.support = support;
    }

    /** What a run would charge; without a month, for the next one that is due (at the latest the current month). */
    @Transactional(readOnly = true)
    public DepreciationRunDto preview(LocalDate month) {
        var wanted = month == null ? Checks.firstOfMonth(BusinessTime.today()) : month;
        var inService = store.list(FixedAsset.class, IN_SERVICE, wanted);
        var latest = month == null ? latest() : null;
        if (latest != null) {
            var due = firstDue(inService, latest.getMonth().plusMonths(1), wanted);
            wanted = due == null ? wanted : due;
        }
        return DepreciationRunDto.preview(DepreciationRun.create(wanted, inService, support.decimals()));
    }

    /** Newest first, without their lines. */
    @Transactional(readOnly = true)
    public List<DepreciationRunDto> list() {
        return store.top(DepreciationRun.class, 120, "select r from DepreciationRun r order by r.month desc, r.createdAt desc").stream().map(DepreciationRunDto::withoutLines).toList();
    }

    @Transactional(readOnly = true)
    public DepreciationRunDto get(UUID id) { return DepreciationRunDto.of(found(store.find(DepreciationRun.class, id), id)); }

    public DepreciationRunDto create(CreateDepreciationRunRequest r) {
        support.lockChanges();
        if (support.anyOpen(DepreciationRun.class, null) || support.anyOpen(AssetDisposal.class, null) || support.anyOpen(AssetAdjustment.class, null)) {
            throw FaErrors.RUN_PENDING.toException();
        }
        var inService = store.lockList(FixedAsset.class, IN_SERVICE, r.month());
        var latest = latest();
        if (latest != null) {
            var next = latest.getMonth().plusMonths(1);
            var expected = r.month().isBefore(next) ? next : firstDue(inService, next, r.month().minusMonths(1));
            if (expected != null) {
                throw FaErrors.runOutOfSequence(expected).toException();
            }
        }
        var run = DepreciationRun.create(r.month(), inService, support.decimals());
        support.save(run, DepreciationRun.RECORD_TYPE);
        post(run, inService);
        return DepreciationRunDto.of(run);
    }

    public DepreciationRunDto approve(UUID id, ApprovalDecisionRequest decision) {
        return change(id, run -> {
            FaSupport.approve(run, decision);
            post(run, lockAssets(run));
        });
    }

    public DepreciationRunDto reject(UUID id, ApprovalDecisionRequest decision) { return change(id, run -> FaSupport.reject(run, decision)); }

    /** Again, after the ledger refused it. */
    public DepreciationRunDto post(UUID id) {
        return change(id, run -> {
            FaSupport.checkReadyToPost(run);
            post(run, lockAssets(run));
        });
    }

    /** The latest run that was not rejected. */
    private DepreciationRun latest() {
        return store.first(DepreciationRun.class, "select r from DepreciationRun r where r.status <> ?1 order by r.month desc", ApprovalStatus.Rejected);
    }

    /** The first month something is due; a month without (all written off, the next asset bought later) needs no run. */
    private LocalDate firstDue(List<FixedAsset> inService, LocalDate from, LocalDate through) {
        for (var month = from; !month.isAfter(through); month = month.plusMonths(1)) {
            var m = month;
            if (inService.stream().anyMatch(a -> !a.project(m, support.decimals()).isEmpty())) {
                return month;
            }
        }
        return null;
    }

    private List<FixedAsset> lockAssets(DepreciationRun run) {
        return store.lockList(FixedAsset.class, "select a from FixedAsset a where a.id in ?1 order by a.id", run.getLines().stream().map(DepreciationRunLine::getAssetId).toList());
    }

    private void post(DepreciationRun run, List<FixedAsset> locked) {
        support.postIfApproved(run, DepreciationRun.RECORD_TYPE, run.journalDate(), "Depreciation " + run.getMonth().toString().substring(0, 7), run.journalLines(), () -> {
            var byId = locked.stream().collect(Collectors.toMap(FixedAsset::getId, Function.identity()));
            for (var line : run.getLines()) {
                var asset = byId.get(line.getAssetId());
                if (asset == null) {
                    throw FaErrors.assetNotFound(line.getAssetId()).toException();
                }
                asset.applyDepreciation(run.getMonth(), line.getAmount());
            }
        });
    }

    private DepreciationRunDto change(UUID id, Consumer<DepreciationRun> work) {
        var run = found(store.lock(DepreciationRun.class, id), id);
        work.accept(run);
        store.flush();
        return DepreciationRunDto.of(run);
    }

    private static DepreciationRun found(DepreciationRun run, UUID id) {
        if (run == null) {
            throw FaErrors.runNotFound(id).toException();
        }
        return run;
    }
}
