package com.zen36.hr.api;

import com.zen36.infrastructure.api.RowImport;
import com.zen36.hr.application.*;
import com.zen36.hr.application.HrDtos.*;
import com.zen36.hr.application.StaffContractDtos.RehireRequest;
import com.zen36.hr.domain.HrErrors;
import com.zen36.infrastructure.auditing.ApprovalDecisionRequest;
import com.zen36.infrastructure.security.AllowAnonymous;
import com.zen36.infrastructure.security.RequirePermission;
import jakarta.validation.Valid;
import java.math.BigDecimal;
import java.nio.charset.StandardCharsets;
import java.time.LocalDate;
import java.util.List;
import java.util.UUID;
import org.springframework.http.HttpStatus;
import org.springframework.http.MediaType;
import org.springframework.http.ResponseEntity;
import org.springframework.web.bind.annotation.*;

/** The HR routes of the contract. */
public final class HrControllers {

    private HrControllers() { }

    @RestController
    @RequestMapping("/api/v1/hr/accounts")
    public static class PayAccounts {

        private final HrSetupService setup;

        public PayAccounts(HrSetupService setup) { this.setup = setup; }

        /** Active GL accounts to choose from in pay items (names only), for users who may not see the ledger. */
        @GetMapping
        @RequirePermission("hr.payroll.view")
        public List<PayAccountDto> list() { return setup.listAccounts(); }
    }

    @RestController
    @RequestMapping("/api/v1/hr/pay-items")
    public static class PayItems {

        private final HrSetupService setup;

        public PayItems(HrSetupService setup) { this.setup = setup; }

        @GetMapping
        @RequirePermission("hr.payroll.view")
        public List<PayItemDto> list() { return setup.listPayItems(); }

        @GetMapping("/{code}")
        @RequirePermission("hr.payroll.view")
        public PayItemDto get(@PathVariable String code) { return setup.getPayItem(code); }

        @PostMapping
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("hr.pay_items.edit")
        public PayItemDto create(@Valid @RequestBody CreatePayItemRequest request) { return setup.createPayItem(request); }

        /** The Kenyan statutory items that are missing (PAYE, NSSF, SHIF, housing levy, NITA), with the rates in force. Answers with those added. */
        @PostMapping("/kenya")
        @RequirePermission("hr.pay_items.edit")
        public List<PayItemDto> addKenyan(@Valid @RequestBody AddKenyanItemsRequest request) { return setup.addKenyanItems(request); }

        /** Name, order and accounts, from the next run on. */
        @PutMapping("/{code}")
        @RequirePermission("hr.pay_items.edit")
        public PayItemDto update(@PathVariable String code, @Valid @RequestBody UpdatePayItemRequest request) { return setup.updatePayItem(code, request); }

        /** Add a rate version (statutory rate change) effective from a date. Earlier versions keep applying to earlier periods. */
        @PostMapping("/{code}/rates")
        @RequirePermission("hr.pay_items.edit")
        public PayItemDto addRate(@PathVariable String code, @Valid @RequestBody AddPayItemRateRequest request) { return setup.addPayItemRate(code, request); }

        @PostMapping("/{code}/activate")
        @RequirePermission("hr.pay_items.edit")
        public PayItemDto activate(@PathVariable String code) { return setup.setPayItemActive(code, true); }

        @PostMapping("/{code}/deactivate")
        @RequirePermission("hr.pay_items.edit")
        public PayItemDto deactivate(@PathVariable String code) { return setup.setPayItemActive(code, false); }
    }

    @RestController
    @RequestMapping("/api/v1/hr/employees")
    public static class Employees {

        private final HrSetupService setup;
        private final PayrollService payroll;
        private final PayrollReturnsService returns;
        private final RowImport rowImport;

        public Employees(HrSetupService setup, PayrollService payroll, PayrollReturnsService returns, RowImport rowImport) {
            this.setup = setup;
            this.payroll = payroll;
            this.returns = returns;
            this.rowImport = rowImport;
        }

        @GetMapping
        @RequirePermission("hr.employees.view")
        public List<EmployeeDto> list() { return setup.listEmployees(); }

        @GetMapping("/{code}")
        @RequirePermission("hr.employees.view")
        public EmployeeDto get(@PathVariable String code) { return setup.getEmployee(code); }

        @PostMapping
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("hr.employees.edit")
        public EmployeeDto create(@Valid @RequestBody CreateEmployeeRequest request) { return setup.createEmployee(request); }

        @PostMapping("/import")
        @RequirePermission("hr.employees.edit")
        public RowImport.Result importRows(@Valid @RequestBody RowImport.Request<CreateEmployeeRequest> request) { return rowImport.run(request, setup::createEmployee); }

        @PutMapping("/{code}")
        @RequirePermission("hr.employees.edit")
        public EmployeeDto update(@PathVariable String code, @Valid @RequestBody UpdateEmployeeRequest request) { return setup.updateEmployee(code, request); }

        /** The employee's payslips, newest first. */
        @GetMapping("/{code}/payslips")
        @RequirePermission("hr.payroll.view")
        public List<EmployeePayslipDto> payslips(@PathVariable String code) { return payroll.listPayslips(code); }

        /** Somebody who left comes back, with a new staff number that points to the old one. */
        @PostMapping("/{code}/rehire")
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("hr.employees.edit")
        public EmployeeDto rehire(@PathVariable String code, @Valid @RequestBody RehireRequest request) { return setup.rehire(code, request); }

        /** KRA PIN, ID, NSSF and SHA numbers, for the returns. */
        @PutMapping("/{code}/tax-numbers")
        @RequirePermission("hr.employees.edit")
        public EmployeeDto setTaxNumbers(@PathVariable String code, @Valid @RequestBody TaxNumbersDto request) { return setup.setTaxNumbers(code, request); }

        /** What they earned and what was deducted in each month of a year (P9), for their own tax return. */
        @GetMapping("/{code}/tax-card/{year}")
        @RequirePermission("hr.payroll.view")
        public TaxCardDto taxCard(@PathVariable String code, @PathVariable int year) { return returns.taxCard(code, year); }

        /** Replace the employee's own pay items (statutory items that apply to all are not assigned). */
        @PutMapping("/{code}/pay-items")
        @RequirePermission("hr.pay_items.edit")
        public EmployeeDto setPayItems(@PathVariable String code, @Valid @RequestBody SetEmployeePayItemsRequest request) { return setup.setEmployeePayItems(code, request); }
    }

    @RestController
    @RequestMapping("/api/v1/hr/payroll-returns")
    public static class PayrollReturns {

        private final PayrollReturnsService returns;

        public PayrollReturns(PayrollReturnsService returns) { this.returns = returns; }

        /** What a month's approved payroll owes each authority, line by line, and what is missing to file it. */
        @GetMapping("/{year}/{month}")
        @RequirePermission("hr.payroll.view")
        public PayrollReturnsDto get(@PathVariable int year, @PathVariable int month) { return returns.month(year, month); }
    }

    @RestController
    @RequestMapping("/api/v1/hr/payroll-runs")
    public static class PayrollRuns {

        private final PayrollService payroll;

        public PayrollRuns(PayrollService payroll) { this.payroll = payroll; }

        @GetMapping
        @RequirePermission("hr.payroll.view")
        public List<PayrollRunDto> list() { return payroll.list(); }

        /** Calculate a month without saving anything. */
        @GetMapping("/preview")
        @RequirePermission("hr.payroll.view")
        public PayrollRunDto preview(@RequestParam LocalDate period, @RequestParam LocalDate payDate) { return payroll.preview(new CreatePayrollRunRequest(period, payDate)); }

        @GetMapping("/{id}")
        @RequirePermission("hr.payroll.view")
        public PayrollRunDto get(@PathVariable UUID id) { return payroll.get(id); }

        @PostMapping
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("hr.payroll.run")
        public PayrollRunDto create(@Valid @RequestBody CreatePayrollRunRequest request) { return payroll.create(request); }

        @PostMapping("/{id}/approve")
        @RequirePermission("hr.payroll.approve")
        public PayrollRunDto approve(@PathVariable UUID id, @RequestBody(required = false) ApprovalDecisionRequest request) { return payroll.approve(id, request); }

        @PostMapping("/{id}/reject")
        @RequirePermission("hr.payroll.approve")
        public PayrollRunDto reject(@PathVariable UUID id, @RequestBody(required = false) ApprovalDecisionRequest request) { return payroll.reject(id, request); }

        /** Retry posting an approved run the ledger refused earlier (see postingError). */
        @PostMapping("/{id}/post")
        @RequirePermission("hr.payroll.run")
        public PayrollRunDto post(@PathVariable UUID id) {
            var run = payroll.post(id);
            if (run.postingError() != null) {
                throw HrErrors.postingFailed(run.number(), run.postingError()).toException(); // saved by now; the caller still has to hear about it
            }
            return run;
        }
    }

    @RestController
    @RequestMapping("/api/v1/hr/work-week")
    public static class WorkWeek {

        private final WorkWeekService week;

        public WorkWeek(WorkWeekService week) { this.week = week; }

        /** Working hours per day of the week, and the public holidays. */
        @GetMapping
        @RequirePermission({"hr.leave.request", "hr.leave.view", "hr.leave.manage", "hr.attendance.view", "hr.attendance.manage"})
        public WorkWeekDto get() { return week.get(); }

        /** All seven days and all holidays, as they shall be. */
        @PutMapping
        @RequirePermission({"hr.leave.manage", "hr.attendance.manage"})
        public WorkWeekDto set(@Valid @RequestBody WorkWeekDto request) { return week.set(request); }
    }

    @RestController
    @RequestMapping("/api/v1/hr/leave")
    public static class Leave {

        private final LeaveService leave;

        public Leave(LeaveService leave) { this.leave = leave; }

        @GetMapping("/types")
        @RequirePermission({"hr.leave.view", "hr.leave.manage", "hr.leave.request"})
        public List<LeaveTypeDto> types() { return leave.types(); }

        @PostMapping("/types")
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("hr.leave.manage")
        public LeaveTypeDto createType(@Valid @RequestBody CreateLeaveTypeRequest request) { return leave.createType(request); }

        @PutMapping("/types/{code}")
        @RequirePermission("hr.leave.manage")
        public LeaveTypeDto updateType(@PathVariable String code, @Valid @RequestBody UpdateLeaveTypeRequest request) { return leave.updateType(code, request); }

        /** How many days it would take: without rest days and holidays, unless the type counts them. */
        @GetMapping("/days")
        @RequirePermission({"hr.leave.request", "hr.leave.manage"})
        public LeaveDaysDto days(@RequestParam String typeCode, @RequestParam LocalDate from, @RequestParam LocalDate to, @RequestParam(defaultValue = "1") BigDecimal portion) {
            return leave.count(typeCode, from, to, portion);
        }

        /** The signed-in person's own year. */
        @GetMapping("/mine")
        @RequirePermission("hr.leave.request")
        public LeaveYearDto mine(@RequestParam int year) { return leave.mine(year); }

        @PostMapping("/mine")
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("hr.leave.request")
        public LeaveRequestDto ask(@Valid @RequestBody AskLeaveRequest request) { return leave.ask(request); }

        /** Leave that falls on any day from..to (at most 400 days), latest first. */
        @GetMapping("/requests")
        @RequirePermission("hr.leave.view")
        public List<LeaveRequestDto> list(@RequestParam LocalDate from, @RequestParam LocalDate to) { return leave.list(from, to); }

        /** HR enters it for somebody. */
        @PostMapping("/requests")
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("hr.leave.manage")
        public LeaveRequestDto enter(@Valid @RequestBody EnterLeaveRequest request) { return leave.enter(request); }

        /** One's own, or anybody's with hr.leave.view. */
        @GetMapping("/requests/{id}")
        @RequirePermission({"hr.leave.view", "hr.leave.request"})
        public LeaveRequestDto get(@PathVariable UUID id) { return leave.get(id); }

        /** Not by whoever entered it, and never for oneself. */
        @PostMapping("/requests/{id}/approve")
        @RequirePermission("hr.leave.approve")
        public LeaveRequestDto approve(@PathVariable UUID id, @RequestBody(required = false) ApprovalDecisionRequest request) { return leave.decide(id, true, request); }

        @PostMapping("/requests/{id}/reject")
        @RequirePermission("hr.leave.approve")
        public LeaveRequestDto reject(@PathVariable UUID id, @RequestBody(required = false) ApprovalDecisionRequest request) { return leave.decide(id, false, request); }

        /** One's own until it starts; HR any time. The days come back. */
        @PostMapping("/requests/{id}/cancel")
        @RequirePermission({"hr.leave.request", "hr.leave.manage"})
        public LeaveRequestDto cancel(@PathVariable UUID id, @RequestBody(required = false) CancelLeaveRequest request) {
            return leave.cancel(id, request == null ? null : request.reason());
        }

        @GetMapping("/balances")
        @RequirePermission("hr.leave.view")
        public List<EmployeeLeaveDto> balances(@RequestParam int year) { return leave.balances(year); }

        /** One employee's year: balances, what was changed by hand, and all leave. */
        @GetMapping("/balances/{employeeCode}")
        @RequirePermission("hr.leave.view")
        public LeaveYearDto of(@PathVariable String employeeCode, @RequestParam int year) { return leave.of(employeeCode, year); }

        /** More or fewer days by hand: an opening balance or a correction. */
        @PostMapping("/adjustments")
        @RequirePermission("hr.leave.manage")
        public LeaveYearDto adjust(@Valid @RequestBody AdjustLeaveRequest request) { return leave.adjust(request); }

        /** What is left of a year goes to the next, up to what each type allows. Can be repeated. */
        @PostMapping("/carry-over/{year}")
        @RequirePermission("hr.leave.manage")
        public CarryOverResultDto carryOver(@PathVariable int year) { return leave.carryOver(year); }
    }

    @RestController
    @RequestMapping("/api/v1/hr/attendance")
    public static class Attendance {

        private final AttendanceService attendance;
        private final ClockService clocking;

        public Attendance(AttendanceService attendance, ClockService clocking) {
            this.attendance = attendance;
            this.clocking = clocking;
        }

        /** The signed-in person's own month. */
        @GetMapping("/mine")
        @RequirePermission("hr.attendance.clock")
        public MyAttendanceDto mine(@RequestParam LocalDate period) { return attendance.mine(period); }

        /** In or out, for oneself: with the code on the screen at a work place, or by location. */
        @PostMapping("/mine")
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("hr.attendance.clock")
        public ClockedDto clock(@Valid @RequestBody ClockRequest request) { return clocking.clockMine(request); }

        /** Everybody's day. */
        @GetMapping("/days/{day}")
        @RequirePermission("hr.attendance.view")
        public AttendanceRegisterDto day(@PathVariable LocalDate day) { return attendance.day(day); }

        /** Everybody's month, given by its first day. */
        @GetMapping("/months/{period}")
        @RequirePermission("hr.attendance.view")
        public List<AttendanceMonthRowDto> month(@PathVariable LocalDate period) { return attendance.month(period); }

        /** One person's day with every clocking and where it was made. */
        @GetMapping("/days/{day}/employees/{employeeCode}")
        @RequirePermission("hr.attendance.view")
        public AttendanceOneDto one(@PathVariable LocalDate day, @PathVariable String employeeCode) { return attendance.one(employeeCode, day); }

        /** What HR says about a day wins over the clock; without a mark the clock counts again. Not for oneself. */
        @PutMapping("/days/{day}/employees/{employeeCode}/mark")
        @RequirePermission("hr.attendance.manage")
        public AttendanceOneDto mark(@PathVariable LocalDate day, @PathVariable String employeeCode, @Valid @RequestBody MarkDayRequest request) {
            return attendance.mark(employeeCode, day, request);
        }

        /** A clocking that was missed. Not for oneself. */
        @PostMapping("/employees/{employeeCode}/events")
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("hr.attendance.manage")
        public AttendanceOneDto add(@PathVariable String employeeCode, @Valid @RequestBody AddClockEventRequest request) { return attendance.add(employeeCode, request); }

        /** A wrong clocking no longer counts, but stays in view. Not for oneself. */
        @PostMapping("/events/{id}/void")
        @RequirePermission("hr.attendance.manage")
        public AttendanceOneDto voidOne(@PathVariable UUID id, @Valid @RequestBody VoidClockEventRequest request) { return attendance.cancel(id, request.reason()); }
    }

    @RestController
    @RequestMapping("/api/v1/hr/clock")
    public static class Clock {

        private final ClockSetupService setup;
        private final ClockService clocking;

        public Clock(ClockSetupService setup, ClockService clocking) {
            this.setup = setup;
            this.clocking = clocking;
        }

        /** Users to link employees to, and the ways of clocking in that are switched on. */
        @GetMapping("/choices")
        @RequirePermission("hr.attendance.manage")
        public ClockChoicesDto choices() { return setup.choices(); }

        @GetMapping("/places")
        @RequirePermission({"hr.attendance.manage", "hr.attendance.screen"})
        public List<WorkPlaceDto> places() { return setup.places(); }

        @PostMapping("/places")
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("hr.attendance.manage")
        public WorkPlaceDto createPlace(@Valid @RequestBody WorkPlaceRequest request) { return setup.createPlace(request); }

        @PutMapping("/places/{code}")
        @RequirePermission("hr.attendance.manage")
        public WorkPlaceDto updatePlace(@PathVariable String code, @Valid @RequestBody WorkPlaceRequest request) { return setup.updatePlace(code, request); }

        /** What the screen at a work place shows now: the code to scan (new every half minute) and whether a PIN can be typed. */
        @GetMapping("/places/{code}/screen")
        @RequirePermission("hr.attendance.screen")
        public ClockScreenDto screen(@PathVariable String code) { return clocking.screen(code); }

        /** In or out with staff number and PIN, on the shared tablet. */
        @PostMapping("/pin")
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("hr.attendance.screen")
        public ClockedDto pin(@Valid @RequestBody PinClockRequest request) { return clocking.clockWithPin(request); }

        @GetMapping("/devices")
        @RequirePermission("hr.attendance.manage")
        public List<ClockDeviceDto> devices() { return setup.devices(); }

        /** The key is in the answer this once. */
        @PostMapping("/devices")
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("hr.attendance.manage")
        public ClockDeviceKeyDto createDevice(@Valid @RequestBody ClockDeviceRequest request) { return setup.createDevice(request); }

        @PutMapping("/devices/{code}")
        @RequirePermission("hr.attendance.manage")
        public ClockDeviceDto updateDevice(@PathVariable String code, @Valid @RequestBody ClockDeviceRequest request) { return setup.updateDevice(code, request); }

        /** A new key; the old one stops working at once. */
        @PostMapping("/devices/{code}/key")
        @RequirePermission("hr.attendance.manage")
        public ClockDeviceKeyDto newKey(@PathVariable String code) { return setup.newKey(code); }

        /** How the clock knows each employee: user, phone, number on the reader, PIN, and whether they may work remotely. */
        @GetMapping("/staff")
        @RequirePermission("hr.attendance.manage")
        public List<StaffSignInDto> staff() { return setup.staff(); }

        @PutMapping("/staff/{employeeCode}")
        @RequirePermission("hr.attendance.manage")
        public StaffSignInDto setStaff(@PathVariable String employeeCode, @Valid @RequestBody StaffSignInRequest request) { return setup.setStaff(employeeCode, request); }

        /** For fingerprint, face and card readers: what they saw, with the device's key in the X-Device-Key header. */
        @PostMapping("/devices/{code}/events")
        @AllowAnonymous
        public DeviceEventsResultDto fromDevice(@PathVariable String code, @Valid @RequestBody DeviceEventsRequest request, @RequestHeader(name = "X-Device-Key", required = false) String key) {
            return clocking.fromDevice(code, key, request);
        }

        /** For the USSD gateway (Africa's Talking form). It cannot send headers, so the key is in the address, which is not logged. */
        @PostMapping(path = "/ussd/{code}", consumes = MediaType.APPLICATION_FORM_URLENCODED_VALUE, produces = MediaType.TEXT_PLAIN_VALUE)
        @AllowAnonymous
        public ResponseEntity<String> ussd(@PathVariable String code, @RequestParam(required = false) String key, @RequestParam(required = false) String phoneNumber,
                                           @RequestParam(required = false) String text) {
            return ResponseEntity.ok().contentType(new MediaType(MediaType.TEXT_PLAIN, StandardCharsets.UTF_8)).body(clocking.ussd(code, key, phoneNumber, text));
        }
    }

    @RestController
    @RequestMapping("/api/v1/hr/leaving")
    public static class Leaving {

        private final LeavingService leaving;
        private final PayrollService payroll;

        public Leaving(LeavingService leaving, PayrollService payroll) {
            this.leaving = leaving;
            this.payroll = payroll;
        }

        /** What everybody who leaves has to clear. */
        @GetMapping("/setup")
        @RequirePermission({"hr.leaving.view", "hr.leaving.manage"})
        public LeavingSetupDto setup() { return leaving.setup(); }

        @PutMapping("/setup")
        @RequirePermission("hr.leaving.manage")
        public LeavingSetupDto setChecks(@Valid @RequestBody SetClearanceChecksRequest request) { return leaving.setChecks(request); }

        @GetMapping
        @RequirePermission("hr.leaving.view")
        public List<LeavingRowDto> list() { return leaving.list(); }

        /** Enters a notice; the employee gets the last day. */
        @PostMapping
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("hr.leaving.manage")
        public LeavingDto enter(@Valid @RequestBody EnterNoticeRequest request) { return leaving.enter(request); }

        @GetMapping("/{id}")
        @RequirePermission("hr.leaving.view")
        public LeavingDto get(@PathVariable UUID id) { return leaving.get(id); }

        @PutMapping("/{id}")
        @RequirePermission("hr.leaving.manage")
        public LeavingDto change(@PathVariable UUID id, @Valid @RequestBody ChangeNoticeRequest request) { return leaving.change(id, request); }

        /** They stay after all. */
        @PostMapping("/{id}/withdraw")
        @RequirePermission("hr.leaving.manage")
        public LeavingDto withdraw(@PathVariable UUID id, @Valid @RequestBody WithdrawNoticeRequest request) { return leaving.withdraw(id, request); }

        @PostMapping("/{id}/items")
        @RequirePermission({"hr.leaving.manage", "hr.leaving.clear"})
        public LeavingDto addItem(@PathVariable UUID id, @Valid @RequestBody ClearanceCheckDto request) { return leaving.addItem(id, request); }

        @PutMapping("/{id}/items/{itemId}")
        @RequirePermission("hr.leaving.clear")
        public LeavingDto decide(@PathVariable UUID id, @PathVariable UUID itemId, @Valid @RequestBody DecideClearanceRequest request) {
            return leaving.decide(id, itemId, request);
        }

        /** All is settled: what is due can be paid. */
        @PostMapping("/{id}/clear")
        @RequirePermission("hr.leaving.clear")
        public LeavingDto clear(@PathVariable UUID id) { return leaving.clear(id); }

        /** One payroll run per month held, less what was not given back. Each waits for approval like every payroll. */
        @PostMapping("/{id}/final-pay")
        @RequirePermission("hr.payroll.run")
        public LeavingDto finalPay(@PathVariable UUID id, @Valid @RequestBody FinalPayRequest request) { return payroll.finalPay(id, request); }
    }
}
