package com.zen36.hr.application;

import com.zen36.sharedkernel.Weekday;
import com.zen36.hr.domain.*;
import com.zen36.infrastructure.auditing.ApprovalStatus;
import jakarta.validation.Valid;
import jakarta.validation.constraints.*;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.time.LocalTime;
import java.time.OffsetDateTime;
import java.util.Comparator;
import java.util.List;
import java.util.UUID;

/** Request and response shapes, field for field the same as the .NET DTOs (camelCase JSON). */
public final class HrDtos {

    private HrDtos() { }

    public enum LeavingState {
        /** Works until the last day. */
        Serving,

        /** The last day has passed; something is still to be cleared. */
        Clearing,
        Cleared,
        Withdrawn
    }

    public enum PayrollReturnProblem {
        NoKraPin,
        NoIdNumber,
        NoNssfNumber,
        NoShaNumber,

        /** Paid, but nothing was deducted for a tax that everybody owes. */
        WithoutPension,
        WithoutHealth,
        WithoutHousingLevy,

        /** No pay item is marked for this tax (What). */
        TaxNotSetUp,

        /** A run (What) still waits for approval and is not counted. */
        RunWaiting,

        /** A final pay (What) was approved after the return was due: a return already filed has to be amended. */
        ApprovedLate
    }

    public record CreatePayItemRequest(String code, String name, @NotNull PayItemKind kind, @NotNull PayMethod method, @NotNull PayBasis basis, boolean taxable,
                           boolean reducesTaxable, boolean appliesToAll, int sequence, String expenseAccountCode, String liabilityAccountCode, boolean byDaysPaid,
                           PayrollTax tax) { }

    /** Where the Kenyan items are booked: what the employer pays on top, and what is owed to each authority. */
    public record AddKenyanItemsRequest(String expenseAccountCode, String incomeTaxAccountCode, String pensionAccountCode, String healthAccountCode,
                           String housingLevyAccountCode, String trainingLevyAccountCode) { }

    /** How the item is worked out (kind, method, basis, tax) never changes; an account cannot be left out or added. */
    public record UpdatePayItemRequest(String name, int sequence, String expenseAccountCode, String liabilityAccountCode, boolean byDaysPaid, PayrollTax tax) { }

    /** An active GL account to choose from, for users who may not see the ledger. */
    public record PayAccountDto(String code, String name, String type) { }

    public record BandRequest(@NotNull BigDecimal from, @NotNull BigDecimal rate) { }

    /** Percent items: a rate and perhaps a cap. Band items: bands (the first from 0), perhaps a relief and a cap. */
    public record AddPayItemRateRequest(@NotNull LocalDate effectiveFrom, BigDecimal rate, BigDecimal cap, BigDecimal relief, List<@NotNull @Valid BandRequest> bands, BigDecimal minimum,
                                        BigDecimal amount) {
        PayItemRate.Terms terms() {
            var steps = bands == null ? List.<PayItemRate.Band>of() : bands.stream().map(b -> new PayItemRate.Band(b.from(), b.rate())).toList();
            return new PayItemRate.Terms(rate, cap, relief, steps, minimum, amount);
        }
    }

    public record PayItemRateDto(LocalDate effectiveFrom, BigDecimal rate, BigDecimal cap, BigDecimal relief, List<BandRequest> bands, BigDecimal minimum, BigDecimal amount) {
        static PayItemRateDto of(PayItemRate r) {
            return new PayItemRateDto(r.getEffectiveFrom(), r.getRate(), r.getCap(), r.getRelief(), r.getBands().stream().map(b -> new BandRequest(b.getFromAmount(), b.getRate())).toList(),
                r.getMinimum(), r.getAmount());
        }
    }

    public record PayItemDto(UUID id, String code, String name, PayItemKind kind, PayMethod method, PayBasis basis, boolean taxable, boolean reducesTaxable, boolean appliesToAll, int sequence,
                             String expenseAccountCode, String liabilityAccountCode, boolean byDaysPaid, PayrollTax tax, boolean isActive, List<PayItemRateDto> rates) {
        static PayItemDto of(PayItem i) {
            return new PayItemDto(i.getId(), i.getCode(), i.getName(), i.getKind(), i.getMethod(), i.getBasis(), i.isTaxable(), i.isReducesTaxable(), i.isAppliesToAll(), i.getSequence(),
                i.getExpenseAccountCode(), i.getLiabilityAccountCode(), i.isByDaysPaid(), i.getTax(), i.isActive(),
                i.getRates().stream().sorted(Comparator.comparing(PayItemRate::getEffectiveFrom)).map(PayItemRateDto::of).toList());
        }
    }

    public record TaxNumbersDto(String kraPin, String idNumber, String nssfNumber, String shaNumber) {
        static TaxNumbersDto of(Employee e) { return new TaxNumbersDto(e.getKraPin(), e.getIdNumber(), e.getNssfNumber(), e.getShaNumber()); }
    }

    public record CreateEmployeeRequest(String code, String name, String department, String jobTitle, @NotNull LocalDate hireDate, LocalDate exitDate,
                           @NotNull BigDecimal basicSalary) { }

    public record UpdateEmployeeRequest(String name, String department, String jobTitle, LocalDate exitDate, @NotNull BigDecimal basicSalary, LocalDate hireDate) { }

    public record EmployeePayItemRequest(String payItemCode, BigDecimal amount) { }

    public record SetEmployeePayItemsRequest(List<@NotNull @Valid EmployeePayItemRequest> items) { }

    public record EmployeePayItemDto(String payItemCode, BigDecimal amount) {
        static EmployeePayItemDto of(EmployeePayItem p) {
            return new EmployeePayItemDto(p.getPayItemCode(), p.getAmount());
        }
    }

    public record EmployeeDto(UUID id, String code, String name, String department, String jobTitle, LocalDate hireDate, LocalDate exitDate, BigDecimal basicSalary, boolean hasGivenNotice,
                              TaxNumbersDto taxNumbers, List<EmployeePayItemDto> payItems, String previousCode) {
        static EmployeeDto of(Employee e) {
            return new EmployeeDto(e.getId(), e.getCode(), e.getName(), e.getDepartment(), e.getJobTitle(), e.getHireDate(), e.getExitDate(), e.getBasicSalary(), e.isHasGivenNotice(),
                TaxNumbersDto.of(e), e.getPayItems().stream().sorted(Comparator.comparing(EmployeePayItem::getPayItemCode)).map(p -> new EmployeePayItemDto(p.getPayItemCode(), p.getAmount())).toList(),
                e.getPreviousCode());
        }
    }

    public record CreatePayrollRunRequest(@NotNull LocalDate period, @NotNull LocalDate payDate) { }

    public record PayslipLineDto(String payItemCode, String payItemName, PayItemKind kind, BigDecimal amount) {
        static PayslipLineDto of(PayslipLine l) {
            return new PayslipLineDto(l.getPayItemCode(), l.getPayItemName(), l.getKind(), l.getAmount());
        }
    }

    public record PayslipDto(String employeeCode, String employeeName, BigDecimal basic, BigDecimal gross, BigDecimal taxable, BigDecimal deductions, BigDecimal employerCost,
                           BigDecimal net, BigDecimal fullBasic, BigDecimal workingDays, BigDecimal notEmployedDays, BigDecimal unpaidLeaveDays, BigDecimal absentDays,
                           BigDecimal suspendedDays, List<PayslipLineDto> lines) {
        static PayslipDto of(Payslip p) {
            return new PayslipDto(p.getEmployeeCode(), p.getEmployeeName(), p.getBasic(), p.getGross(), p.getTaxable(), p.getDeductions(), p.getEmployerCost(), p.getNet(),
                p.getFullBasic(), p.getWorkingDays(), p.getNotEmployedDays(), p.getUnpaidLeaveDays(), p.getAbsentDays(), p.getSuspendedDays(),
                p.getLines().stream().map(PayslipLineDto::of).toList());
        }
    }

    /** departureId: the final pay of one person. held, in a preview: who is left out as their pay waits for clearance. Lists come without payslips. */
    public record PayrollRunDto(UUID id, String number, LocalDate period, LocalDate payDate, BigDecimal grossTotal, BigDecimal deductionsTotal, BigDecimal employerCostTotal, BigDecimal netTotal,
                                UUID journalId, String postingError, ApprovalStatus status, String verifiedBy, OffsetDateTime verifiedAt, String verifierRemarks, String changedBy,
                                UUID departureId, List<String> held, List<PayslipDto> payslips) {
        static PayrollRunDto of(PayrollRun r) { return of(r, List.of(), r.getPayslips()); }

        static PayrollRunDto of(PayrollRun r, List<String> held, List<Payslip> payslips) {
            return new PayrollRunDto(r.getId(), r.getNumber(), r.getPeriod(), r.getPayDate(), r.getGrossTotal(), r.getDeductionsTotal(), r.getEmployerCostTotal(), r.getNetTotal(),
                r.getJournalId(), r.getPostingError(), r.getStatus(), r.getVerifiedBy(), r.getVerifiedAt(), r.getVerifierRemarks(), r.getMaker(), r.getDepartureId(), held,
                payslips.stream().map(PayslipDto::of).toList());
        }
    }

    /** One employee's payslip with the run it belongs to. */
    public record EmployeePayslipDto(UUID runId, String runNumber, LocalDate period, LocalDate payDate, UUID journalId, ApprovalStatus status, PayslipDto payslip) { }

    public record WorkDayDto(Weekday day, LocalTime from, LocalTime to) { }

    public record HolidayDto(LocalDate date, String name, boolean everyYear) {
        static HolidayDto of(Holiday h) {
            return new HolidayDto(h.getDate(), h.getName(), h.isEveryYear());
        }
    }

    /** The week and the holidays, as a whole. */
    public record WorkWeekDto(List<WorkDayDto> days, List<HolidayDto> holidays) { }

    public record CreateLeaveTypeRequest(String code, String name, BigDecimal daysPerYear, boolean isPaid, boolean countsAllDays, @NotNull BigDecimal carryOverDays) { }

    public record UpdateLeaveTypeRequest(String name, BigDecimal daysPerYear, boolean isPaid, @NotNull BigDecimal carryOverDays, boolean isActive) { }

    public record LeaveTypeDto(String code, String name, BigDecimal daysPerYear, boolean isPaid, boolean countsAllDays, BigDecimal carryOverDays, boolean isActive) {
        static LeaveTypeDto of(LeaveType t) {
            return new LeaveTypeDto(t.getCode(), t.getName(), t.getDaysPerYear(), t.isPaid(), t.isCountsAllDays(), t.getCarryOverDays(), t.isActive());
        }
    }

    /** portion: 1 for whole days; 0.25, 0.5 or 0.75 of one day (then from = to). */
    public record AskLeaveRequest(String typeCode, @NotNull LocalDate from, @NotNull LocalDate to, BigDecimal portion, LocalTime startTime, String reason) {
        public AskLeaveRequest { portion = portion == null ? BigDecimal.ONE : portion; }

        LeaveRequest.Span span() { return new LeaveRequest.Span(from, to, portion, startTime); }
    }

    /** HR enters it for somebody. */
    public record EnterLeaveRequest(String employeeCode, String typeCode, @NotNull LocalDate from, @NotNull LocalDate to, BigDecimal portion, LocalTime startTime, String reason) {
        AskLeaveRequest leave() { return new AskLeaveRequest(typeCode, from, to, portion, startTime, reason); }
    }

    public record CancelLeaveRequest(String reason) { }

    public record LeaveRequestDto(UUID id, String number, String employeeCode, String employeeName, String typeName, LocalDate from, LocalDate to, BigDecimal portion,
                           LocalTime startTime, BigDecimal days, String reason, ApprovalStatus status, String createdBy, String verifiedBy, OffsetDateTime verifiedAt,
                           String verifierRemarks, OffsetDateTime cancelledAt, String cancelledBy, String cancelReason) {
        static LeaveRequestDto of(LeaveRequest r) {
            return new LeaveRequestDto(r.getId(), r.getNumber(), r.getEmployeeCode(), r.getEmployeeName(), r.getTypeName(), r.getFromDate(), r.getToDate(), r.getPortion(),
                r.getStartTime(), r.getDays(), r.getReason(), r.getStatus(), r.getCreatedBy(), r.getVerifiedBy(), r.getVerifiedAt(), r.getVerifierRemarks(),
                r.getCancelledAt(), r.getCancelledBy(), r.getCancelReason());
        }
    }

    /** How many days a leave would take, and the holidays in it. */
    public record LeaveDaysDto(BigDecimal days, List<HolidayDto> holidays) { }

    public record LeaveBalanceDto(String typeCode, String typeName, boolean countsAllDays, BigDecimal entitled, BigDecimal adjusted, BigDecimal taken, BigDecimal waiting, BigDecimal left) {
        static LeaveBalanceDto of(LeaveBalance b) {
            return new LeaveBalanceDto(b.type().getCode(), b.type().getName(), b.type().isCountsAllDays(), b.entitled(), b.adjusted(), b.taken(), b.waiting(), b.left());
        }
    }

    public record EmployeeLeaveDto(String employeeCode, String employeeName, String department, List<LeaveBalanceDto> balances) { }

    public record LeaveAdjustmentDto(String typeName, BigDecimal days, boolean isCarryOver, String reason, String by, OffsetDateTime at) { }

    /** Somebody's leave in one year. */
    public record LeaveYearDto(String employeeCode, String employeeName, int year, List<LeaveBalanceDto> balances, List<LeaveAdjustmentDto> adjustments,
                           List<LeaveRequestDto> requests) { }

    public record AdjustLeaveRequest(String employeeCode, String typeCode, int year, @NotNull BigDecimal days, String reason) { }

    public record CarryOverResultDto(int employees, BigDecimal days) { }

    public record WorkPlaceRequest(String code, String name, Double latitude, Double longitude, int radiusMeters, boolean scanNeedsLocation, Boolean isActive) {
        WorkPlace.Details details() { return new WorkPlace.Details(name, latitude, longitude, radiusMeters, scanNeedsLocation, isActive == null || isActive); }
    }

    public record WorkPlaceDto(String code, String name, Double latitude, Double longitude, int radiusMeters, boolean scanNeedsLocation, boolean isActive) {
        static WorkPlaceDto of(WorkPlace p) {
            return new WorkPlaceDto(p.getCode(), p.getName(), p.getLatitude(), p.getLongitude(), p.getRadiusMeters(), p.isScanNeedsLocation(), p.isActive());
        }
    }

    public record ClockDeviceRequest(String code, String name, @NotNull ClockDeviceKind kind, String placeCode, Boolean isActive) {
        public ClockDeviceRequest { isActive = isActive == null || isActive; }
    }

    public record ClockDeviceDto(String code, String name, ClockDeviceKind kind, String placeCode, String placeName, boolean isActive, OffsetDateTime lastEventAt) { }

    /** key: Shown this once: only its hash is kept. */
    public record ClockDeviceKeyDto(ClockDeviceDto device, String key) { }

    public record StaffSignInDto(String employeeCode, String employeeName, String department, String userName, String phone, String deviceNumber, boolean mayWorkRemotely, boolean hasPin) {
        static StaffSignInDto of(Employee e, boolean hasPin) {
            return new StaffSignInDto(e.getCode(), e.getName(), e.getDepartment(), e.getUserName(), e.getPhone(), e.getDeviceNumber(), e.isMayWorkRemotely(), hasPin);
        }
    }

    /** pin: Null: the PIN stays as it is. */
    public record StaffSignInRequest(String userName, String phone, String deviceNumber, boolean mayWorkRemotely, String pin) { }

    /** Where things can be chosen from: users to link, and the ways of clocking in that are switched on. */
    public record ClockChoicesDto(List<UserChoiceDto> users, List<ClockMethod> methods) { }

    public record UserChoiceDto(String code, String name) { }

    /** What the screen at a work place shows. No code: scanning is off. */
    public record ClockScreenDto(String placeCode, String placeName, String code, OffsetDateTime until, int codeSeconds, boolean pin) { }

    /** placeCode: With <paramref name="Code"/>: a scan. */
    public record ClockRequest(@NotNull ClockDirection direction, String placeCode, String code, Double latitude, Double longitude, Double accuracyMeters, String note) { }

    public record PinClockRequest(String placeCode, String staffNumber, String pin, @NotNull ClockDirection direction) { }

    /** Said back on the shared tablet and by USSD. */
    public record ClockedDto(String employeeName, ClockDirection direction, OffsetDateTime at) { }

    /** staffNumber: Their number on the device, else the staff number; direction: Null when the device cannot tell: the first is in, the next is out; externalId: The device's own number of it; sent again it is not counted twice. */
    public record DeviceEventRequest(String staffNumber, @NotNull OffsetDateTime at, ClockDirection direction, String externalId) { }

    public record DeviceEventsRequest(List<@NotNull @Valid DeviceEventRequest> events) { }

    public record DeviceRefusalDto(int index, String staffNumber, String reason) { }

    public record DeviceEventsResultDto(int accepted, int repeated, List<DeviceRefusalDto> refused) { }

    public record ClockEventDto(UUID id, OffsetDateTime at, ClockDirection direction, ClockMethod method, String placeName, String deviceName, Double latitude,
                           Double longitude, Integer accuracyMeters, Integer distanceMeters, String note, String enteredBy, OffsetDateTime voidedAt, String voidedBy,
                           String voidReason) { }

    public record AttendanceDayDto(LocalDate day, DayStatus status, OffsetDateTime firstIn, OffsetDateTime lastOut, BigDecimal hours, BigDecimal leaveDays,
                           boolean missingOut, List<ClockMethod> methods, AttendanceMark mark, String note) { }

    public record AttendanceRowDto(String employeeCode, String employeeName, String department, AttendanceDayDto day) { }

    public record AttendanceRegisterDto(LocalDate day, String holiday, List<AttendanceRowDto> rows) { }

    public record AttendanceMonthRowDto(String employeeCode, String employeeName, String department, int present, int late, int absent, int excused, BigDecimal leaveDays,
                           BigDecimal hours, List<AttendanceDayDto> days) { }

    public record AttendanceOneDto(String employeeCode, String employeeName, AttendanceDayDto day, List<ClockEventDto> events) { }

    /** methods: The ways this person can clock in with on their own phone or computer. */
    public record MyAttendanceDto(String employeeCode, String employeeName, boolean clockedIn, OffsetDateTime since, List<ClockMethod> methods, List<AttendanceDayDto> days) { }

    /** mark: Null: what HR said before is taken away and the clock counts again. */
    public record MarkDayRequest(AttendanceMark mark, String note) { }

    public record AddClockEventRequest(@NotNull OffsetDateTime at, @NotNull ClockDirection direction, String note) { }

    public record VoidClockEventRequest(String reason) { }

    public record ClearanceCheckDto(String area, String name) { }

    /** What everybody has to clear, and whether pay waits unless HR says otherwise. */
    public record LeavingSetupDto(boolean holdPay, List<ClearanceCheckDto> checks) { }

    public record SetClearanceChecksRequest(List<@NotNull @Valid ClearanceCheckDto> checks) { }

    public record EnterNoticeRequest(String employeeCode, @NotNull LeavingReason reason, @NotNull LocalDate noticeOn, @NotNull LocalDate lastDay, LocalDate holdFrom,
                           String note) { }

    public record ChangeNoticeRequest(@NotNull LocalDate lastDay, LocalDate holdFrom, String note) { }

    public record WithdrawNoticeRequest(String reason) { }

    public record DecideClearanceRequest(@NotNull ClearanceState state, BigDecimal amount, String note) { }

    public record FinalPayRequest(@NotNull LocalDate payDate) { }

    public record LeavingRowDto(UUID id, String number, String employeeCode, String employeeName, LeavingReason reason, LocalDate noticeOn, LocalDate lastDay,
                           LocalDate holdFrom, LeavingState state, int open) { }

    public record ClearanceItemDto(UUID id, String area, String name, ClearanceState state, BigDecimal amount, String note, String decidedBy, OffsetDateTime decidedAt) {
        static ClearanceItemDto of(ClearanceItem i) {
            return new ClearanceItemDto(i.getId(), i.getArea(), i.getName(), i.getState(), i.getAmount(), i.getNote(), i.getDecidedBy(), i.getDecidedAt());
        }
    }

    public record FinalRunDto(UUID id, String number, LocalDate period, ApprovalStatus status, boolean isPosted, BigDecimal net) { }

    /** ToPay: months held and not paid yet. Owed: charges the final pay was too small for. */
    public record LeavingDto(UUID id, String number, String employeeCode, String employeeName, LeavingReason reason, LocalDate noticeOn, LocalDate lastDay,
                           LocalDate holdFrom, String note, LeavingState state, List<ClearanceItemDto> items, BigDecimal chargesTotal, BigDecimal recovered, BigDecimal owed,
                           List<LocalDate> toPay, List<FinalRunDto> finalRuns, String createdBy, OffsetDateTime clearedAt, String clearedBy, OffsetDateTime withdrawnAt,
                           String withdrawnBy, String withdrawReason) { }

    /** What one authority gets for a month. */
    public record PayrollTaxTotalDto(PayrollTax tax, BigDecimal employee, BigDecimal employer, BigDecimal total) { }

    /** One employee on the month's returns. Tax charged is before the personal relief. */
    public record PayrollReturnLineDto(String employeeCode, String employeeName, TaxNumbersDto numbers, BigDecimal basic, BigDecimal gross, BigDecimal taxable,
                           BigDecimal taxCharged, BigDecimal relief, BigDecimal incomeTax, BigDecimal pensionEmployee, BigDecimal pensionEmployer, BigDecimal health,
                           BigDecimal housingLevyEmployee, BigDecimal housingLevyEmployer, BigDecimal trainingLevy) { }

    /** what: The employee's name, the tax or the number of the run. */
    public record PayrollReturnProblemDto(PayrollReturnProblem problem, String what) { }

    public record PayrollReturnsDto(LocalDate period, LocalDate dueOn, List<String> runs, List<PayrollTaxTotalDto> totals, List<PayrollReturnLineDto> lines,
                           List<PayrollReturnProblemDto> problems) { }

    /** One month of the yearly tax card. */
    public record TaxCardMonthDto(LocalDate period, BigDecimal basic, BigDecimal otherPay, BigDecimal gross, BigDecimal pension, BigDecimal health, BigDecimal housingLevy,
                           BigDecimal otherBeforeTax, BigDecimal taxable, BigDecimal taxCharged, BigDecimal relief, BigDecimal incomeTax) { }

    public record TaxCardDto(String employeeCode, String employeeName, String kraPin, int year, List<TaxCardMonthDto> months) { }
}
