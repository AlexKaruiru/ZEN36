package com.zen36.banking.domain;

import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.code;
import static com.zen36.sharedkernel.Checks.longer;
import static com.zen36.sharedkernel.Checks.unfit;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.util.List;

/** The core banking roles a job gets. A map for the job in a department beats the map for the job anywhere (department null). */
@Entity
@Table(name = "role_maps", schema = "bnk")
public class RoleMap extends AuditableEntity {

    @Column(name = "job_title", nullable = false, length = 100)
    private String jobTitle;

    @Column(name = "department", length = 100)
    private String department;

    @Column(name = "roles", nullable = false, length = 700)
    private String roles;

    protected RoleMap() { }

    public RoleMap(String jobTitle, String department, List<String> roles) {
        if (unfit(jobTitle, 100) || longer(clean(department), 100)) {
            throw BnkErrors.invalid("Job title (up to 100) is required; department up to 100.").toException();
        }
        this.jobTitle = code(jobTitle);
        this.department = clean(department) == null ? null : code(department);
        change(roles);
    }

    public final void change(List<String> coreRoles) { roles = BnkErrors.roles(coreRoles); }

    /** Null when the job has none. */
    public static RoleMap of(List<RoleMap> maps, String jobTitle, String department) {
        var ofJob = maps.stream().filter(m -> m.jobTitle.equals(code(jobTitle))).toList();
        return ofJob.stream().filter(m -> m.department != null && m.department.equals(code(department))).findFirst()
            .orElseGet(() -> ofJob.stream().filter(m -> m.department == null).findFirst().orElse(null));
    }

    public String getJobTitle() { return jobTitle; }

    public String getDepartment() { return department; }

    public String getRoles() { return roles; }
}
