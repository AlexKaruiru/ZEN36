package com.zen36.hr.domain;

import com.zen36.infrastructure.auditing.AuditableEntity;
import com.zen36.sharedkernel.Error;
import jakarta.persistence.*;

/** What everybody who leaves has to clear; copied when the notice is entered. */
@Entity
@Table(name = "clearance_checks", schema = "hr")
public class ClearanceCheck extends AuditableEntity {

    private static final Error INVALID = HrErrors.invalid("Say who checks (at most 50 characters) and what (at most 150).");

    @Column(name = "line_no", nullable = false)
    private int lineNo;

    @Column(name = "area", nullable = false, length = 50)
    private String area;

    @Column(name = "name", nullable = false, length = 150)
    private String name;

    protected ClearanceCheck() { }

    public static ClearanceCheck create(int lineNo, String area, String name) {
        var check = new ClearanceCheck();
        check.lineNo = lineNo;
        check.area = HrErrors.text(area, 50, INVALID);
        check.name = HrErrors.text(name, 150, INVALID);
        return check;
    }

    public int getLineNo() { return lineNo; }

    public String getArea() { return area; }

    public String getName() { return name; }
}
