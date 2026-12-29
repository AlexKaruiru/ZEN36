package com.zen36.hr.application;

import com.zen36.hr.contracts.StaffDirectory;
import com.zen36.infrastructure.persistence.Store;
import java.util.List;
import org.springframework.stereotype.Component;
import org.springframework.transaction.annotation.Transactional;

@Component
class EmployeeDirectory implements StaffDirectory {

    private final Store store;

    EmployeeDirectory(Store store) { this.store = store; }

    @Override
    @Transactional(readOnly = true)
    public List<StaffInfo> staff() {
        return HrSetupService.employees(store).stream().map(e -> new StaffInfo(e.getCode(), e.getName(), e.getDepartment(), e.getJobTitle(), e.getHireDate(), e.getExitDate())).toList();
    }
}
