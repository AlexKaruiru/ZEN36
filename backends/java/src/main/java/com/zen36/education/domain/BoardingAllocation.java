package com.zen36.education.domain;

import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.code;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.util.UUID;

/** A boarder's bed for a term. A student without one is a day scholar that term. */
@Entity
@Table(name = "boarding_allocations", schema = "edu")
public class BoardingAllocation extends AuditableEntity {

    @Column(name = "student_id", nullable = false)
    private UUID studentId;

    @Column(name = "term_id", nullable = false)
    private UUID termId;

    @Column(name = "dormitory_id", nullable = false)
    private UUID dormitoryId;

    @Column(name = "bed_no", length = 10)
    private String bedNo;

    protected BoardingAllocation() { }

    public BoardingAllocation(UUID studentId, UUID termId, UUID dormitoryId, String bedNo) {
        this.studentId = studentId;
        this.termId = termId;
        this.dormitoryId = dormitoryId;
        this.bedNo = clean(code(bedNo));
    }

    public UUID getStudentId() { return studentId; }

    public UUID getTermId() { return termId; }

    public UUID getDormitoryId() { return dormitoryId; }

    public String getBedNo() { return bedNo; }
}
