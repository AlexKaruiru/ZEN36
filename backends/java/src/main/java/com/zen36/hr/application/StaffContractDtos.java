package com.zen36.hr.application;

import com.zen36.hr.domain.*;
import jakarta.validation.constraints.NotNull;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.time.OffsetDateTime;
import java.util.List;
import java.util.UUID;

/** Contracts, suspensions and coming back, as in the contract. */
public final class StaffContractDtos {

    private StaffContractDtos() { }

    /** lastDay: when it really ends. stillHere: it ended and the person still works here. */
    public record StaffContractDto(UUID id, String number, String employeeCode, String employeeName, StaffContractKind kind, LocalDate startsOn, LocalDate endsOn, LocalDate lastDay,
                                   LocalDate probationEndsOn, LocalDate confirmedOn, String confirmedBy, String note, StaffContractState state, boolean isLatest, boolean stillHere,
                                   String createdBy, OffsetDateTime cancelledAt, String cancelledBy, String cancelReason, List<ContractFileDto> files) { }

    /** name: of a template; null: a signed copy. */
    public record ContractFileDto(UUID id, String name, String fileName, long sizeBytes, String addedBy, OffsetDateTime addedAt) { }

    public record StaffWithoutContractDto(String employeeCode, String employeeName, LocalDate hireDate) { }

    public record StaffContractsDto(List<StaffContractDto> contracts, List<StaffWithoutContractDto> without, int remindDays, int mostProbationMonths) { }

    public record AddStaffContractRequest(String employeeCode, @NotNull StaffContractKind kind, @NotNull LocalDate startsOn, LocalDate endsOn, LocalDate probationEndsOn, String note) {
        StaffContract.Terms terms() { return new StaffContract.Terms(kind, startsOn, endsOn, probationEndsOn, note); }
    }

    public record ChangeStaffContractRequest(@NotNull StaffContractKind kind, @NotNull LocalDate startsOn, LocalDate endsOn, LocalDate probationEndsOn, String note) {
        StaffContract.Terms terms() { return new StaffContract.Terms(kind, startsOn, endsOn, probationEndsOn, note); }
    }

    public record ConfirmStaffContractRequest(@NotNull LocalDate confirmedOn) { }

    public record CancelRecordRequest(String reason) { }

    public record SuspensionRowDto(UUID id, String number, String employeeCode, String employeeName, LocalDate fromDate, LocalDate expectedUntil, LocalDate endedOn, int payPercent,
                                   SuspensionState state, SuspensionOutcome outcome) { }

    /** days: whole days not paid; 0: the payroll was made before the suspension was entered. */
    public record SuspensionMonthDto(LocalDate period, String runNumber, BigDecimal days, BigDecimal withheld, boolean counted) { }

    public record SuspensionDto(UUID id, String number, String employeeCode, String employeeName, LocalDate fromDate, LocalDate expectedUntil, LocalDate endedOn, int payPercent,
                                boolean closeSignIn, String reason, SuspensionState state, SuspensionOutcome outcome, String endNote, List<SuspensionMonthDto> months, String createdBy,
                                OffsetDateTime endedAt, String endedBy, OffsetDateTime cancelledAt, String cancelledBy, String cancelReason) { }

    public record SuspendRequest(String employeeCode, @NotNull LocalDate fromDate, LocalDate expectedUntil, int payPercent, boolean closeSignIn, String reason) {
        Suspension.Terms terms() { return new Suspension.Terms(expectedUntil, payPercent, closeSignIn, reason); }
    }

    public record ChangeSuspensionRequest(LocalDate expectedUntil, int payPercent, boolean closeSignIn, String reason) {
        Suspension.Terms terms() { return new Suspension.Terms(expectedUntil, payPercent, closeSignIn, reason); }
    }

    public record EndSuspensionRequest(@NotNull LocalDate endedOn, @NotNull SuspensionOutcome outcome, String note) { }

    public record RehireRequest(String code, @NotNull LocalDate hireDate, String department, String jobTitle, @NotNull BigDecimal basicSalary) { }
}
