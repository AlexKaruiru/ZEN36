package com.zen36.banking.application;

import com.zen36.banking.domain.*;
import jakarta.validation.Valid;
import jakarta.validation.constraints.*;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.time.OffsetDateTime;
import java.util.List;
import java.util.UUID;

/** Request and response shapes, field for field the same as the .NET DTOs (camelCase JSON). */
public final class BankingDtos {

    private BankingDtos() { }

    public record BranchMapRequest(String orgUnitCode, String coreBranchCode) { }

    public record BranchMapDto(UUID id, String orgUnitCode, String coreBranchCode) {
        static BranchMapDto of(BranchMap m) { return new BranchMapDto(m.getId(), m.getOrgUnitCode(), m.getCoreBranchCode()); }
    }

    public record RoleMapRequest(String jobTitle, List<String> roles, String department) { }

    public record RoleMapDto(UUID id, String jobTitle, String department, List<String> roles) {
        static RoleMapDto of(RoleMap m) { return new RoleMapDto(m.getId(), m.getJobTitle(), m.getDepartment(), List.of(m.getRoles().split(","))); }
    }

    public record GlMapRequest(String coreAccount, String accountCode) { }

    public record GlMapDto(UUID id, String coreAccount, String accountCode) {
        static GlMapDto of(GlMap m) { return new GlMapDto(m.getId(), m.getCoreAccount(), m.getAccountCode()); }
    }

    /** A user that already exists in core banking, loaded once when the link starts. */
    public record RegisterCoreUserRequest(String staffCode, String name, String coreUserId, String coreBranchCode, List<String> roles) { }

    public record CoreUserDto(String staffCode, String name, String coreUserId, String coreBranchCode, List<String> roles, CoreUserStatus status, OffsetDateTime disabledAt) {
        static CoreUserDto of(CoreUser u) {
            return new CoreUserDto(u.getStaffCode(), u.getName(), u.getCoreUserId(), u.getCoreBranchCode(), List.of(u.getRoles().split(",")), u.getStatus(), u.getDisabledAt());
        }
    }

    /** Branch and roles default to the staff member's mapped ones. */
    public record RaiseAccessRequest(String staffCode, @NotNull AccessKind kind, String coreBranchCode, List<String> roles, String note) { }

    public record RejectAccessRequest(String reason) { }

    public record AccessRequestDto(String number, AccessKind kind, AccessReason reason, String staffCode, String name, String coreBranchCode, List<String> roles, String note, AccessStatus status,
                                   String requestedBy, String approvedBy, int attempts, String lastError, String coreUserId, OffsetDateTime createdAt, OffsetDateTime completedAt) {
        static AccessRequestDto of(AccessRequest r) {
            return new AccessRequestDto(r.getNumber(), r.getKind(), r.getReason(), r.getStaffCode(), r.getName(), r.getCoreBranchCode(), List.of(r.getRoles().split(",")), r.getNote(), r.getStatus(),
                r.getRequestedBy(), r.getApprovedBy(), r.getAttempts(), r.getLastError(), r.getCoreUserId(), r.getCreatedAt(), r.getCompletedAt());
        }
    }

    public record SkippedStaffDto(String staffCode, String name, String reason) { }

    /** What a sync with HR raised, and staff it could not handle. */
    public record AccessSyncDto(LocalDate asOf, List<AccessRequestDto> raised, List<SkippedStaffDto> skipped, List<String> unknownStaff) { }

    public record AccessProcessDto(int done, int failed, List<AccessRequestDto> requests) { }

    public record GlLineInput(String coreAccount, @NotNull BigDecimal debit, @NotNull BigDecimal credit, String name) { }

    public record ImportGlRequest(@NotNull LocalDate businessDate, List<@NotNull @Valid GlLineInput> lines) { }

    public record GlLineDto(String coreAccount, String name, BigDecimal debit, BigDecimal credit, String accountCode) { }

    public record GlBatchDto(LocalDate businessDate, GlBatchStatus status, BigDecimal debit, BigDecimal credit, Long journalNumber, UUID journalId, String postedBy,
                           List<GlLineDto> lines) { }

    /** A day in the list. Unmapped = core accounts without a ledger account: the day cannot be posted yet. */
    public record GlDayDto(LocalDate businessDate, GlBatchStatus status, BigDecimal debit, BigDecimal credit, int lines, int unmapped, Long journalNumber) { }

    /** What the forms offer, for users who may see neither HR, the organisation nor the ledger. linkOn: False: approved access requests cannot be sent yet; staff: Empty for users who only handle GL totals. */
    public record BankingChoicesDto(String systemName, boolean linkOn, String defaultCoreBranch, List<StaffChoiceDto> staff, List<BankingChoiceDto> branches,
                           List<BankingAccountDto> accounts) { }

    public record StaffChoiceDto(String code, String name, String department, String jobTitle, boolean isActive) { }

    public record BankingChoiceDto(String code, String name) { }

    public record BankingAccountDto(String code, String name, String type) { }
}
