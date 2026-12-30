package com.zen36.hr.application;

import com.zen36.hr.domain.Suspension;
import com.zen36.infrastructure.notifications.Reminders;
import com.zen36.infrastructure.persistence.Store;
import java.time.LocalDate;
import java.util.ArrayList;
import java.util.List;
import org.springframework.stereotype.Component;
import org.springframework.transaction.annotation.Transactional;

/** Told to HR: a contract or probation that ends, and a suspension that should be decided. */
@Component
class HrReminders implements Reminders {

    private static final int SUSPENSION_DAYS = 7;

    private final Store store;
    private final StaffContractService contracts;

    HrReminders(Store store, StaffContractService contracts) {
        this.store = store;
        this.contracts = contracts;
    }

    @Override
    @Transactional(readOnly = true)
    public List<Reminder> due(LocalDate today) {
        var due = new ArrayList<Reminder>();
        contracts.toDecide(today).forEach(d -> due.add(new Reminder(d.probation() ? "hr.probation" : "hr.contract", d.contract().getId().toString(), d.contract().getNumber(),
            d.contract().getEmployeeName(), d.due(), "/hr/employees/" + d.contract().getEmployeeCode(), "hr.employees.edit", null)));
        store.list(Suspension.class, "select s from Suspension s where s.endedOn is null and s.cancelledAt is null and s.expectedUntil <= ?1", today.plusDays(SUSPENSION_DAYS))
            .forEach(s -> due.add(new Reminder("hr.suspension", s.getId().toString(), s.getNumber(), s.getEmployeeName(), s.getExpectedUntil(), "/hr/suspensions/" + s.getId(), "hr.leaving.manage", null)));
        return due;
    }
}
