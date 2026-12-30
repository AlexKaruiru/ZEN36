package com.zen36.hr.domain;

import com.zen36.sharedkernel.Ids;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.util.ArrayList;
import java.util.List;
import java.util.UUID;
import java.util.function.Predicate;

/** One employee's month as it was worked out; it never changes. */
@Entity
@Table(name = "payslips", schema = "hr")
public class Payslip {

    @Id
    @Column(name = "id", nullable = false)
    private UUID id = Ids.newId();

    @ManyToOne(optional = false, fetch = FetchType.LAZY)
    @JoinColumn(name = "run_id", nullable = false)
    private PayrollRun parent;

    @Column(name = "employee_id", nullable = false)
    private UUID employeeId;

    @Column(name = "employee_code", nullable = false, length = 20)
    private String employeeCode;

    @Column(name = "employee_name", nullable = false, length = 200)
    private String employeeName;

    @Column(name = "basic", nullable = false, precision = 19, scale = 4)
    private BigDecimal basic = BigDecimal.ZERO;

    /** The basic salary of a whole month, where days were not paid; else null, and the days are 0. */
    @Column(name = "full_basic", precision = 19, scale = 4)
    private BigDecimal fullBasic;

    @Column(name = "working_days", nullable = false, precision = 7, scale = 2)
    private BigDecimal workingDays = BigDecimal.ZERO;

    @Column(name = "not_employed_days", nullable = false, precision = 7, scale = 2)
    private BigDecimal notEmployedDays = BigDecimal.ZERO;

    @Column(name = "unpaid_leave_days", nullable = false, precision = 7, scale = 2)
    private BigDecimal unpaidLeaveDays = BigDecimal.ZERO;

    @Column(name = "absent_days", nullable = false, precision = 7, scale = 2)
    private BigDecimal absentDays = BigDecimal.ZERO;

    /** Whole days not paid: 10 days at half pay are 5. */
    @Column(name = "suspended_days", nullable = false, precision = 7, scale = 2)
    private BigDecimal suspendedDays = BigDecimal.ZERO;

    @Column(name = "gross", nullable = false, precision = 19, scale = 4)
    private BigDecimal gross = BigDecimal.ZERO;

    @Column(name = "taxable", nullable = false, precision = 19, scale = 4)
    private BigDecimal taxable = BigDecimal.ZERO;

    @Column(name = "deductions", nullable = false, precision = 19, scale = 4)
    private BigDecimal deductions = BigDecimal.ZERO;

    @Column(name = "employer_cost", nullable = false, precision = 19, scale = 4)
    private BigDecimal employerCost = BigDecimal.ZERO;

    @Column(name = "net", nullable = false, precision = 19, scale = 4)
    private BigDecimal net = BigDecimal.ZERO;

    @OneToMany(mappedBy = "parent", cascade = CascadeType.PERSIST, orphanRemoval = true)
    @OrderBy("lineNo")
    private List<PayslipLine> lines = new ArrayList<>();

    protected Payslip() { }

    Payslip(PayrollRun run, Employee employee, BigDecimal basic, List<PayslipLine> lines, BigDecimal taxable, PayDays days) {
        parent = run;
        if (!days.isWhole()) {
            fullBasic = employee.getBasicSalary();
            workingDays = days.working();
            notEmployedDays = days.notEmployed();
            unpaidLeaveDays = days.unpaidLeave();
            absentDays = days.absent();
            suspendedDays = days.suspended();
        }
        employeeId = employee.getId();
        employeeCode = employee.getCode();
        employeeName = employee.getName();
        this.basic = basic;
        this.taxable = taxable;
        lines.forEach(l -> this.lines.add(l.of(this, this.lines.size() + 1)));
        gross = basic.add(sum(PayItemKind.Earning));
        deductions = sum(PayItemKind.Deduction);
        employerCost = sum(PayItemKind.EmployerCost);
        net = gross.subtract(deductions);
    }

    private BigDecimal sum(PayItemKind kind) { return sum(l -> l.getKind() == kind); }

    public BigDecimal sum(Predicate<PayslipLine> which) { return lines.stream().filter(which).map(PayslipLine::getAmount).reduce(BigDecimal.ZERO, BigDecimal::add); }

    /** What was taken for things not given back. */
    public BigDecimal charges() { return sum(l -> l.getPayItemCode().equals(PayslipLine.CHARGE_CODE)); }

    public UUID getId() { return id; }

    public PayrollRun getRun() { return parent; }

    public List<PayslipLine> getLines() { return lines; }

    public UUID getEmployeeId() { return employeeId; }

    public String getEmployeeCode() { return employeeCode; }

    public String getEmployeeName() { return employeeName; }

    public BigDecimal getBasic() { return basic; }

    public BigDecimal getFullBasic() { return fullBasic; }

    public BigDecimal getWorkingDays() { return workingDays; }

    public BigDecimal getNotEmployedDays() { return notEmployedDays; }

    public BigDecimal getUnpaidLeaveDays() { return unpaidLeaveDays; }

    public BigDecimal getAbsentDays() { return absentDays; }

    public BigDecimal getSuspendedDays() { return suspendedDays; }

    public BigDecimal getGross() { return gross; }

    public BigDecimal getTaxable() { return taxable; }

    public BigDecimal getDeductions() { return deductions; }

    public BigDecimal getEmployerCost() { return employerCost; }

    public BigDecimal getNet() { return net; }
}
