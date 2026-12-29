package com.zen36.hr.application;

import com.zen36.hr.domain.Payslip;
import com.zen36.infrastructure.auditing.ApprovalStatus;
import com.zen36.infrastructure.persistence.Store;
import java.util.List;
import java.util.UUID;

/** Payslips of one person, newest month first, with the run each belongs to. */
final class Payslips {

    private static final int LIMIT = 120;

    private Payslips() { }

    static List<Payslip> of(Store store, UUID employeeId) {
        return store.top(Payslip.class, LIMIT, "select p from Payslip p join fetch p.parent r where p.employeeId = ?1 order by r.period desc, r.number desc", employeeId);
    }

    /** Not of a run that was rejected. */
    static boolean counts(Payslip slip) { return slip.getRun().getStatus() != ApprovalStatus.Rejected; }
}
