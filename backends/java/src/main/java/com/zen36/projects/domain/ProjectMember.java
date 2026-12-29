package com.zen36.projects.domain;

import com.zen36.sharedkernel.Ids;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.util.UUID;

/** A person on the team, with what an hour of theirs costs and brings. */
@Entity
@Table(name = "members", schema = "prj")
public class ProjectMember {

    @Id
    @Column(name = "id", nullable = false)
    private UUID id = Ids.newId();

    @ManyToOne(optional = false, fetch = FetchType.LAZY)
    @JoinColumn(name = "project_id", nullable = false)
    private Project parent;

    @Column(name = "user_name", nullable = false, length = 100)
    private String userName;

    @Column(name = "role", length = 100)
    private String role;

    @Column(name = "cost_rate", nullable = false, precision = 19, scale = 2)
    private BigDecimal costRate = BigDecimal.ZERO;

    @Column(name = "bill_rate", nullable = false, precision = 19, scale = 2)
    private BigDecimal billRate = BigDecimal.ZERO;

    protected ProjectMember() { }

    ProjectMember(Project parent, String userName) {
        this.parent = parent;
        this.userName = userName;
    }

    void change(String role, BigDecimal costRate, BigDecimal billRate) {
        this.role = role;
        this.costRate = costRate;
        this.billRate = billRate;
    }

    public UUID getId() { return id; }

    public String getUserName() { return userName; }

    public String getRole() { return role; }

    public BigDecimal getCostRate() { return costRate; }

    public BigDecimal getBillRate() { return billRate; }
}
