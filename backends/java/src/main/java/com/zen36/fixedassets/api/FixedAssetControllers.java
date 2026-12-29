package com.zen36.fixedassets.api;

import com.zen36.fixedassets.application.*;
import com.zen36.fixedassets.application.FixedAssetDtos.*;
import com.zen36.fixedassets.domain.FaErrors;
import com.zen36.infrastructure.security.RequirePermission;
import jakarta.validation.Valid;
import java.time.LocalDate;
import java.util.List;
import java.util.UUID;
import org.springframework.http.HttpStatus;
import org.springframework.web.bind.annotation.*;

/** The 37 fa routes of the contract, the same as the controllers of Zen36.Modules.FixedAssets. */
public final class FixedAssetControllers {

    private FixedAssetControllers() { }

    /** The refusal is saved by now; the caller still has to hear about it. */
    private static <T extends Posted> T posted(T document) {
        if (document.postingError() != null) {
            throw FaErrors.postingFailed(document.number(), document.postingError()).toException();
        }
        return document;
    }

    @RestController
    @RequestMapping("/api/v1/fa/accounts")
    public static class AssetAccounts {

        private final AssetCategoryService service;

        public AssetAccounts(AssetCategoryService service) { this.service = service; }

        @GetMapping
        @RequirePermission("fa.assets.view")
        public List<AssetAccountDto> list() { return service.accounts(); }
    }

    @RestController
    @RequestMapping("/api/v1/fa/categories")
    public static class AssetCategories {

        private final AssetCategoryService service;

        public AssetCategories(AssetCategoryService service) { this.service = service; }

        @GetMapping
        @RequirePermission("fa.assets.view")
        public List<AssetCategoryDto> list() { return service.list(); }

        @GetMapping("/{code}")
        @RequirePermission("fa.assets.view")
        public AssetCategoryDto get(@PathVariable String code) { return service.get(code); }

        @PostMapping
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("fa.categories.edit")
        public AssetCategoryDto create(@Valid @RequestBody CreateAssetCategoryRequest request) { return service.create(request); }

        @PutMapping("/{code}")
        @RequirePermission("fa.categories.edit")
        public AssetCategoryDto update(@PathVariable String code, @Valid @RequestBody UpdateAssetCategoryRequest request) { return service.update(code, request); }

        @PostMapping("/{code}/activate")
        @RequirePermission("fa.categories.edit")
        public AssetCategoryDto activate(@PathVariable String code) { return service.setActive(code, true); }

        @PostMapping("/{code}/deactivate")
        @RequirePermission("fa.categories.edit")
        public AssetCategoryDto deactivate(@PathVariable String code) { return service.setActive(code, false); }
    }

    @RestController
    @RequestMapping("/api/v1/fa/assets")
    public static class Assets {

        private final FixedAssetService service;

        public Assets(FixedAssetService service) { this.service = service; }

        @GetMapping
        @RequirePermission("fa.assets.view")
        public List<AssetDto> list(@RequestParam(required = false) String category, @RequestParam(defaultValue = "false") boolean includeDisposed) { return service.list(category, includeDisposed); }

        @GetMapping("/{id}/schedule")
        @RequirePermission("fa.assets.view")
        public List<ScheduleRowDto> schedule(@PathVariable UUID id, @RequestParam(defaultValue = "0") int months) { return service.schedule(id, months == 0 ? 60 : months); }

        @PutMapping("/{id}/terms")
        @RequirePermission("fa.assets.edit")
        public AssetDto correct(@PathVariable UUID id, @Valid @RequestBody AssetTermsRequest request) { return service.correct(id, request); }

        @PutMapping("/{id}/details")
        @RequirePermission("fa.assets.edit")
        public AssetDto updateDetails(@PathVariable UUID id, @RequestBody UpdateAssetDetailsRequest request) { return service.updateDetails(id, request); }

        @PostMapping("/{id}/transfers")
        @RequirePermission("fa.assets.transfer")
        public AssetDto transfer(@PathVariable UUID id, @Valid @RequestBody TransferAssetRequest request) { return service.transfer(id, request); }

        @GetMapping("/{id}/transfers")
        @RequirePermission("fa.assets.view")
        public List<AssetTransferDto> transfers(@PathVariable UUID id) { return service.transfers(id); }

        @GetMapping("/{id}")
        @RequirePermission("fa.assets.view")
        public AssetDto get(@PathVariable UUID id) { return service.get(id); }

        @PostMapping
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("fa.assets.edit")
        public AssetDto create(@Valid @RequestBody CreateAssetRequest request) { return service.create(request); }

        @PostMapping("/{id}/approve")
        @RequirePermission("fa.assets.approve")
        public AssetDto approve(@PathVariable UUID id, @RequestBody(required = false) ApprovalDecisionRequest decision) { return service.approve(id, decision); }

        @PostMapping("/{id}/reject")
        @RequirePermission("fa.assets.approve")
        public AssetDto reject(@PathVariable UUID id, @RequestBody(required = false) ApprovalDecisionRequest decision) { return service.reject(id, decision); }

        @PostMapping("/{id}/post")
        @RequirePermission("fa.assets.approve")
        public AssetDto post(@PathVariable UUID id) { return posted(service.post(id)); }
    }

    @RestController
    @RequestMapping("/api/v1/fa/depreciation-runs")
    public static class DepreciationRuns {

        private final DepreciationService service;

        public DepreciationRuns(DepreciationService service) { this.service = service; }

        @GetMapping
        @RequirePermission("fa.assets.view")
        public List<DepreciationRunDto> list() { return service.list(); }

        @GetMapping("/preview")
        @RequirePermission("fa.assets.view")
        public DepreciationRunDto preview(@RequestParam(required = false) LocalDate month) { return service.preview(month); }

        @GetMapping("/{id}")
        @RequirePermission("fa.assets.view")
        public DepreciationRunDto get(@PathVariable UUID id) { return service.get(id); }

        @PostMapping
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("fa.depreciation.run")
        public DepreciationRunDto create(@Valid @RequestBody CreateDepreciationRunRequest request) { return service.create(request); }

        @PostMapping("/{id}/approve")
        @RequirePermission("fa.depreciation.approve")
        public DepreciationRunDto approve(@PathVariable UUID id, @RequestBody(required = false) ApprovalDecisionRequest decision) { return service.approve(id, decision); }

        @PostMapping("/{id}/reject")
        @RequirePermission("fa.depreciation.approve")
        public DepreciationRunDto reject(@PathVariable UUID id, @RequestBody(required = false) ApprovalDecisionRequest decision) { return service.reject(id, decision); }

        @PostMapping("/{id}/post")
        @RequirePermission("fa.depreciation.approve")
        public DepreciationRunDto post(@PathVariable UUID id) { return posted(service.post(id)); }
    }

    @RestController
    @RequestMapping("/api/v1/fa/disposals")
    public static class Disposals {

        private final DisposalService service;

        public Disposals(DisposalService service) { this.service = service; }

        @GetMapping
        @RequirePermission("fa.assets.view")
        public List<DisposalDto> list() { return service.list(); }

        @GetMapping("/{id}")
        @RequirePermission("fa.assets.view")
        public DisposalDto get(@PathVariable UUID id) { return service.get(id); }

        @PostMapping
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("fa.disposals.edit")
        public DisposalDto create(@Valid @RequestBody CreateDisposalRequest request) { return service.create(request); }

        @PostMapping("/{id}/approve")
        @RequirePermission("fa.disposals.approve")
        public DisposalDto approve(@PathVariable UUID id, @RequestBody(required = false) ApprovalDecisionRequest decision) { return service.approve(id, decision); }

        @PostMapping("/{id}/reject")
        @RequirePermission("fa.disposals.approve")
        public DisposalDto reject(@PathVariable UUID id, @RequestBody(required = false) ApprovalDecisionRequest decision) { return service.reject(id, decision); }

        @PostMapping("/{id}/post")
        @RequirePermission("fa.disposals.approve")
        public DisposalDto post(@PathVariable UUID id) { return posted(service.post(id)); }
    }

    @RestController
    @RequestMapping("/api/v1/fa/adjustments")
    public static class Adjustments {

        private final AdjustmentService service;

        public Adjustments(AdjustmentService service) { this.service = service; }

        @GetMapping
        @RequirePermission("fa.assets.view")
        public List<AdjustmentDto> list(@RequestParam(required = false) UUID assetId) { return service.list(assetId); }

        @GetMapping("/{id}")
        @RequirePermission("fa.assets.view")
        public AdjustmentDto get(@PathVariable UUID id) { return service.get(id); }

        @PostMapping
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("fa.adjustments.edit")
        public AdjustmentDto create(@Valid @RequestBody CreateAdjustmentRequest request) { return service.create(request); }

        @PostMapping("/{id}/approve")
        @RequirePermission("fa.adjustments.approve")
        public AdjustmentDto approve(@PathVariable UUID id, @RequestBody(required = false) ApprovalDecisionRequest decision) { return service.approve(id, decision); }

        @PostMapping("/{id}/reject")
        @RequirePermission("fa.adjustments.approve")
        public AdjustmentDto reject(@PathVariable UUID id, @RequestBody(required = false) ApprovalDecisionRequest decision) { return service.reject(id, decision); }

        @PostMapping("/{id}/post")
        @RequirePermission("fa.adjustments.approve")
        public AdjustmentDto post(@PathVariable UUID id) { return posted(service.post(id)); }
    }
}
