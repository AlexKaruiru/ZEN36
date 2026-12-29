package com.zen36.fixedassets.application;


import static com.zen36.sharedkernel.Checks.orZero;

import com.zen36.fixedassets.domain.*;
import com.zen36.infrastructure.auditing.ApprovalStatus;
import jakarta.validation.Valid;
import jakarta.validation.constraints.*;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.time.OffsetDateTime;
import java.util.List;
import java.util.UUID;

/** Request and response shapes, field for field the same as the .NET DTOs (camelCase JSON). changedBy = the maker. */
public final class FixedAssetDtos {

    private FixedAssetDtos() { }

    /** What a document that posts to the ledger can be asked: did the ledger refuse it? */
    public interface Posted {
        String number();

        String postingError();
    }

    public record ApprovalDecisionRequest(String remarks) { }

    /** A GL account to choose from in asset forms. */
    public record AssetAccountDto(String code, String name, String type) { }

    public record AssetCategoryDto(UUID id, String code, String name, DepreciationMethod method, Integer usefulLifeMonths, BigDecimal annualRatePercent, String assetAccountCode,
                                   String accumulatedDepreciationAccountCode, String depreciationExpenseAccountCode, String disposalAccountCode, boolean isActive) {
        static AssetCategoryDto of(AssetCategory c) {
            return new AssetCategoryDto(c.getId(), c.getCode(), c.getName(), c.getMethod(), c.getUsefulLifeMonths(), c.getAnnualRatePercent(), c.getAssetAccountCode(),
                c.getAccumulatedDepreciationAccountCode(), c.getDepreciationExpenseAccountCode(), c.getDisposalAccountCode(), c.isActive());
        }
    }

    public record CreateAssetCategoryRequest(@NotBlank @Size(max = 20) String code, @NotBlank @Size(max = 200) String name, @NotNull DepreciationMethod method, Integer usefulLifeMonths,
                                             BigDecimal annualRatePercent, String assetAccountCode, String accumulatedDepreciationAccountCode, String depreciationExpenseAccountCode,
                                             String disposalAccountCode) { }

    public record UpdateAssetCategoryRequest(String name, @NotNull DepreciationMethod method, Integer usefulLifeMonths, BigDecimal annualRatePercent, String assetAccountCode,
                                             String accumulatedDepreciationAccountCode, String depreciationExpenseAccountCode, String disposalAccountCode) { }

    public record AssetTermsRequest(@NotNull LocalDate acquisitionDate, @NotNull BigDecimal cost, BigDecimal residualValue, @NotBlank @Size(max = 20) String fundingAccountCode,
                                    LocalDate depreciationStartMonth, BigDecimal openingAccumulatedDepreciation, LocalDate depreciatedToMonth) {
        AssetTerms toTerms() {
            return new AssetTerms(acquisitionDate, cost, orZero(residualValue), fundingAccountCode, depreciationStartMonth, orZero(openingAccumulatedDepreciation), depreciatedToMonth);
        }
    }

    public record CreateAssetRequest(@NotBlank @Size(max = 20) String categoryCode, @NotBlank @Size(max = 200) String name, @Size(max = 500) String description,
                                     @Size(max = 100) String location, @Size(max = 100) String serialNumber, @NotNull @Valid AssetTermsRequest terms) { }

    public record UpdateAssetDetailsRequest(String name, String description, String location, String serialNumber) { }

    public record AssetDto(UUID id, String number, String name, String description, String location, String serialNumber, String categoryCode, LocalDate acquisitionDate, BigDecimal cost,
                           BigDecimal residualValue, String fundingAccountCode, DepreciationMethod method, Integer usefulLifeMonths, BigDecimal annualRatePercent,
                           LocalDate depreciationStartMonth, BigDecimal accumulatedDepreciation, BigDecimal netBookValue, LocalDate depreciatedToMonth, LocalDate disposedOn,
                           ApprovalStatus status, UUID journalId, String postingError, String verifiedBy, OffsetDateTime verifiedAt, String verifierRemarks, String changedBy) implements Posted {
        static AssetDto of(FixedAsset a) {
            return new AssetDto(a.getId(), a.getNumber(), a.getName(), a.getDescription(), a.getLocation(), a.getSerialNumber(), a.getCategoryCode(), a.getAcquisitionDate(), a.getCost(),
                a.getResidualValue(), a.getFundingAccountCode(), a.getMethod(), a.getUsefulLifeMonths(), a.getAnnualRatePercent(), a.getDepreciationStartMonth(),
                a.getAccumulatedDepreciation(), a.getNetBookValue(), a.getDepreciatedToMonth(), a.getDisposedOn(), a.getStatus(), a.getJournalId(), a.getPostingError(),
                a.getVerifiedBy(), a.getVerifiedAt(), a.getVerifierRemarks(), a.getMaker());
        }
    }

    public record ScheduleRowDto(LocalDate month, BigDecimal charge, BigDecimal accumulated, BigDecimal netBookValue) {
        static ScheduleRowDto of(ScheduleRow r) { return new ScheduleRowDto(r.month(), r.charge(), r.accumulated(), r.netBookValue()); }
    }

    public record DepreciationRunLineDto(UUID assetId, String assetNumber, String expenseAccountCode, String accumulatedAccountCode, BigDecimal amount) { }

    /** A preview has no id and no status. */
    public record DepreciationRunDto(UUID id, String number, LocalDate month, BigDecimal total, ApprovalStatus status, UUID journalId, String postingError, String verifiedBy,
                                     OffsetDateTime verifiedAt, String verifierRemarks, String changedBy, List<DepreciationRunLineDto> lines) implements Posted {
        static DepreciationRunDto of(DepreciationRun r) { return of(r, false, true); }

        static DepreciationRunDto preview(DepreciationRun r) { return of(r, true, true); }

        /** For the list: one line per asset would load thousands. */
        static DepreciationRunDto withoutLines(DepreciationRun r) { return of(r, false, false); }

        private static DepreciationRunDto of(DepreciationRun r, boolean preview, boolean lines) {
            return new DepreciationRunDto(preview ? null : r.getId(), r.getNumber(), r.getMonth(), r.getTotal(), preview ? null : r.getStatus(), r.getJournalId(), r.getPostingError(),
                r.getVerifiedBy(), r.getVerifiedAt(), r.getVerifierRemarks(), r.getMaker(), !lines ? List.of() : r.getLines().stream()
                .map(l -> new DepreciationRunLineDto(l.getAssetId(), l.getAssetNumber(), l.getExpenseAccountCode(), l.getAccumulatedAccountCode(), l.getAmount())).toList());
        }
    }

    public record CreateDepreciationRunRequest(@NotNull LocalDate month) { }

    public record CreateDisposalRequest(@NotNull UUID assetId, @NotNull LocalDate disposalDate, @PositiveOrZero BigDecimal proceeds, @Size(max = 20) String proceedsAccountCode,
                                        @NotBlank @Size(max = 200) String reason) { }

    public record DisposalDto(UUID id, String number, UUID assetId, String assetNumber, LocalDate disposalDate, BigDecimal proceeds, String proceedsAccountCode, String reason,
                              BigDecimal gainOrLoss, ApprovalStatus status, UUID journalId, String postingError, String verifiedBy, OffsetDateTime verifiedAt, String verifierRemarks,
                              String changedBy) implements Posted {
        static DisposalDto of(AssetDisposal d) {
            return new DisposalDto(d.getId(), d.getNumber(), d.getAssetId(), d.getAssetNumber(), d.getDisposalDate(), d.getProceeds(), d.getProceedsAccountCode(), d.getReason(),
                d.getGainOrLoss(), d.getStatus(), d.getJournalId(), d.getPostingError(), d.getVerifiedBy(), d.getVerifiedAt(), d.getVerifierRemarks(), d.getMaker());
        }
    }

    public record TransferAssetRequest(@NotNull LocalDate date, String toLocation, String reason) { }

    public record AssetTransferDto(UUID id, LocalDate date, String fromLocation, String toLocation, String reason, String createdBy, OffsetDateTime createdAt) {
        static AssetTransferDto of(AssetTransfer t) {
            return new AssetTransferDto(t.getId(), t.getDate(), t.getFromLocation(), t.getToLocation(), t.getReason(), t.getCreatedBy(), t.getCreatedAt());
        }
    }

    public record CreateAdjustmentRequest(@NotNull UUID assetId, @NotNull AdjustmentKind kind, @NotNull LocalDate date, @NotNull @Positive BigDecimal amount,
                                          @NotBlank @Size(max = 20) String contraAccountCode, @NotBlank @Size(max = 200) String reason) { }

    public record AdjustmentDto(UUID id, String number, UUID assetId, String assetNumber, AdjustmentKind kind, LocalDate date, BigDecimal amount, String contraAccountCode, String reason,
                                ApprovalStatus status, UUID journalId, String postingError, String verifiedBy, OffsetDateTime verifiedAt, String verifierRemarks, String changedBy)
        implements Posted {
        static AdjustmentDto of(AssetAdjustment a) {
            return new AdjustmentDto(a.getId(), a.getNumber(), a.getAssetId(), a.getAssetNumber(), a.getKind(), a.getDate(), a.getAmount(), a.getContraAccountCode(), a.getReason(),
                a.getStatus(), a.getJournalId(), a.getPostingError(), a.getVerifiedBy(), a.getVerifiedAt(), a.getVerifierRemarks(), a.getMaker());
        }
    }
}
