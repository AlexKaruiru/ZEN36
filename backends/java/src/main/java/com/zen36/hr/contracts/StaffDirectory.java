package com.zen36.hr.contracts;

import java.time.LocalDate;
import java.util.List;

/** Employees for other modules (bank access, links from schools, hospitals, projects), read only; IStaffDirectory in .NET. */
public interface StaffDirectory {

    List<StaffInfo> staff();

    /** department: as typed in HR; when it is an org unit code (Identity) other modules can work out the branch from it. */
    record StaffInfo(String code, String name, String department, String jobTitle, LocalDate hireDate, LocalDate exitDate) {

        /** Hired on or before the date and not yet left (the exit date is the last day worked). */
        public boolean isActiveOn(LocalDate date) { return !hireDate.isAfter(date) && (exitDate == null || !exitDate.isBefore(date)); }
    }
}
