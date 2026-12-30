package com.zen36.hr.domain;

import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.code;
import static com.zen36.sharedkernel.Checks.fits;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.ArrayList;
import java.util.HashSet;
import java.util.List;
import java.util.Locale;
import java.util.Objects;
import java.util.regex.Pattern;

/** A staff record with the monthly basic salary (base currency) and the non-statutory pay items assigned. */
// Not yet: approval of salary changes (maker-checker), bank details, personal data encryption, org structure.
@Entity
@Table(name = "employees", schema = "hr")
public class Employee extends AuditableEntity {

    private static final Pattern PHONE = Pattern.compile("\\+[1-9][0-9]{7,14}");
    private static final Pattern KRA_PIN = Pattern.compile("[A-Z][0-9]{9}[A-Z]");
    private static final Pattern NUMBER = Pattern.compile("[A-Z0-9/-]{1,20}");

    @Column(name = "code", nullable = false, length = 20)
    private String code;

    @Column(name = "name", nullable = false, length = 200)
    private String name;

    @Column(name = "department", length = 100)
    private String department;

    @Column(name = "job_title", length = 100)
    private String jobTitle;

    @Column(name = "hire_date", nullable = false)
    private LocalDate hireDate;

    @Column(name = "exit_date")
    private LocalDate exitDate;

    @Column(name = "basic_salary", nullable = false, precision = 19, scale = 4)
    private BigDecimal basicSalary = BigDecimal.ZERO;

    /** Who they sign in as: for their own leave and attendance. */
    @Column(name = "user_name", length = 100)
    private String userName;

    /** "+254712345678": who a USSD call is from. */
    @Column(name = "phone", length = 20)
    private String phone;

    /** Their number on the fingerprint or face reader; without one the reader sends the staff number. */
    @Column(name = "device_number", length = 20)
    private String deviceNumber;

    /** May clock in away from every work place, with their location. */
    @Column(name = "may_work_remotely", nullable = false)
    private boolean mayWorkRemotely;

    /** The last day comes from a Departure and is changed there. */
    @Column(name = "has_given_notice", nullable = false)
    private boolean hasGivenNotice;

    /** They came back: the staff number they had before. */
    @Column(name = "previous_code", length = 20)
    private String previousCode;

    /** For the PAYE return and the yearly tax card. */
    @Column(name = "kra_pin", length = 11)
    private String kraPin;

    /** National ID or passport. */
    @Column(name = "id_number", length = 20)
    private String idNumber;

    @Column(name = "nssf_number", length = 20)
    private String nssfNumber;

    @Column(name = "sha_number", length = 20)
    private String shaNumber;

    @OneToMany(mappedBy = "parent", cascade = CascadeType.PERSIST, orphanRemoval = true)
    @OrderBy("payItemCode")
    private List<EmployeePayItem> payItems = new ArrayList<>();

    protected Employee() { }

    public static Employee create(String code, String name, String department, String jobTitle, LocalDate hireDate, LocalDate exitDate, BigDecimal basicSalary) {
        var employee = new Employee();
        employee.code = HrErrors.checkedCode(code);
        employee.hireDate = hireDate;
        employee.update(name, department, jobTitle, exitDate, basicSalary, null);
        return employee;
    }

    /**
     * Somebody who left comes back: a new record, as leave, attendance and pay start again. What tells who they are moves over; the old record keeps the tax
     * numbers its payslips were made with. Afterwards {@link #letGo} the old one, before the new one is saved.
     */
    public static Employee rehire(Employee old, String code, String department, String jobTitle, LocalDate hireDate, BigDecimal basicSalary) {
        if (old.exitDate == null || !old.exitDate.isBefore(hireDate)) {
            throw HrErrors.NOT_LEFT.toException();
        }
        var back = create(code, old.name, department, jobTitle, hireDate, null, basicSalary);
        back.previousCode = old.code;
        back.kraPin = old.kraPin;
        back.idNumber = old.idNumber;
        back.nssfNumber = old.nssfNumber;
        back.shaNumber = old.shaNumber;
        back.userName = old.userName;
        back.phone = old.phone;
        back.deviceNumber = old.deviceNumber;
        back.mayWorkRemotely = old.mayWorkRemotely;
        return back;
    }

    /** The user, phone and reader number belong to one record only. */
    public void letGo() {
        userName = null;
        phone = null;
        deviceNumber = null;
    }

    /** hired: only to correct it; null keeps the one on record. */
    public void update(String name, String department, String jobTitle, LocalDate exitDate, BigDecimal basicSalary, LocalDate hired) {
        var from = hired == null ? hireDate : hired;
        this.name = HrErrors.text(name, 200, HrErrors.CODE_INVALID);
        if (basicSalary.signum() < 0 || !fits(basicSalary, 2) || (exitDate != null && exitDate.isBefore(from))) {
            throw HrErrors.EMPLOYEE_INVALID.toException();
        }
        if (hasGivenNotice && !Objects.equals(exitDate, this.exitDate)) {
            throw HrErrors.LAST_DAY_FROM_NOTICE.toException();
        }
        this.department = HrErrors.optional(department, 100, HrErrors.EMPLOYEE_INVALID);
        this.jobTitle = HrErrors.optional(jobTitle, 100, HrErrors.EMPLOYEE_INVALID);
        hireDate = from;
        this.exitDate = exitDate;
        this.basicSalary = basicSalary;
    }

    /** Employed on any day of the month starting on period. */
    public boolean isActiveIn(LocalDate period) { return !hireDate.isAfter(period.plusMonths(1).minusDays(1)) && (exitDate == null || !exitDate.isBefore(period)); }

    public boolean isEmployedOn(LocalDate day) { return !day.isBefore(hireDate) && (exitDate == null || !day.isAfter(exitDate)); }

    /** Null: they stay after all. */
    void setNotice(LocalDate lastDay) {
        hasGivenNotice = lastDay != null;
        exitDate = lastDay;
    }

    /** What readers and the tablet know them by. */
    public String clockNumber() { return deviceNumber == null ? code : deviceNumber; }

    /** How the clock and their own screens know them. */
    public void setSignIn(String userName, String phone, String deviceNumber, boolean mayWorkRemotely) {
        var number = clean(phone) == null ? null : phone.replaceAll("[ -]", "").trim();
        if (number != null && !PHONE.matcher(number).matches()) {
            throw HrErrors.PHONE_INVALID.toException();
        }
        var user = HrErrors.optional(userName, 100, HrErrors.CODE_INVALID);
        this.userName = user == null ? null : user.toLowerCase(Locale.ROOT);
        this.phone = number;
        this.deviceNumber = clean(deviceNumber) == null ? null : HrErrors.checkedCode(deviceNumber);
        this.mayWorkRemotely = mayWorkRemotely;
    }

    /** How the authorities know them. Empty: not given yet. */
    public void setTaxNumbers(String kraPin, String idNumber, String nssfNumber, String shaNumber) {
        this.kraPin = taxNumber(kraPin, KRA_PIN);
        this.idNumber = taxNumber(idNumber, NUMBER);
        this.nssfNumber = taxNumber(nssfNumber, NUMBER);
        this.shaNumber = taxNumber(shaNumber, NUMBER);
    }

    private static String taxNumber(String value, Pattern pattern) {
        if (clean(value) == null) {
            return null;
        }
        if (!pattern.matcher(code(value)).matches()) {
            throw HrErrors.TAX_NUMBERS_INVALID.toException();
        }
        return code(value);
    }

    /** An item with its amount for one employee: fixed items have one, others none. */
    public record Assignment(PayItem item, BigDecimal amount) { }

    /** Replaces the assigned items. An item that stays keeps its row. */
    public void setPayItems(List<Assignment> items) {
        var seen = new HashSet<String>();
        for (var i : items) {
            var amountOk = i.item().getMethod() == PayMethod.Fixed ? i.amount() != null && i.amount().signum() >= 0 && fits(i.amount(), 2) : i.amount() == null;
            if (!amountOk || i.item().isAppliesToAll() || !seen.add(i.item().getCode())) {
                throw HrErrors.assignmentInvalid(i.item().getCode()).toException();
            }
            if (!i.item().isActive()) {
                throw HrErrors.payItemInactive(i.item().getCode()).toException();
            }
        }
        payItems.removeIf(p -> !seen.contains(p.getPayItemCode()));
        for (var i : items) {
            payItems.stream().filter(p -> p.getPayItemCode().equals(i.item().getCode())).findFirst()
                .ifPresentOrElse(p -> p.setAmount(i.amount()), () -> payItems.add(new EmployeePayItem(this, i.item().getCode(), i.amount())));
        }
    }

    public List<EmployeePayItem> getPayItems() { return payItems; }

    public String getCode() { return code; }

    public String getName() { return name; }

    public String getDepartment() { return department; }

    public String getJobTitle() { return jobTitle; }

    public LocalDate getHireDate() { return hireDate; }

    public LocalDate getExitDate() { return exitDate; }

    public BigDecimal getBasicSalary() { return basicSalary; }

    public String getUserName() { return userName; }

    public String getPhone() { return phone; }

    public String getDeviceNumber() { return deviceNumber; }

    public boolean isMayWorkRemotely() { return mayWorkRemotely; }

    public boolean isHasGivenNotice() { return hasGivenNotice; }

    public String getPreviousCode() { return previousCode; }

    public String getKraPin() { return kraPin; }

    public String getIdNumber() { return idNumber; }

    public String getNssfNumber() { return nssfNumber; }

    public String getShaNumber() { return shaNumber; }
}
