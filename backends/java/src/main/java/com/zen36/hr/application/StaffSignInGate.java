package com.zen36.hr.application;

import com.zen36.hr.domain.Employee;
import com.zen36.hr.domain.Suspension;
import com.zen36.infrastructure.modularity.ModuleRegistry;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.settings.Live;
import com.zen36.sharedkernel.SignInGate;
import java.time.OffsetDateTime;
import java.time.ZoneOffset;
import org.springframework.stereotype.Component;

/** Closed after the last day of work (a setting), and during a suspension that says so. Users who are nobody in HR are left alone. */
@Component
class StaffSignInGate implements SignInGate {

    private final Store store;
    private final ModuleRegistry registry;
    private final Live<HrOptions> options;

    StaffSignInGate(Store store, ModuleRegistry registry, Live<HrOptions> options) {
        this.store = store;
        this.registry = registry;
        this.options = options;
    }

    @Override
    public boolean isClosed(String userName) {
        var employee = registry.isEnabled("hr") ? store.first(Employee.class, "select e from Employee e where e.userName = ?1", userName) : null;
        if (employee == null) {
            return false;
        }
        var today = options.get().dayOf(OffsetDateTime.now(ZoneOffset.UTC));
        var left = employee.getExitDate() != null && employee.getExitDate().isBefore(today);
        return (left && options.get().closeSignInAfterLeaving())
            || store.list(Suspension.class, "select s from Suspension s where s.employeeId = ?1 and s.closeSignIn = true", employee.getId()).stream().anyMatch(s -> s.covers(today));
    }
}
