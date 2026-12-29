package com.zen36.education.domain;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.util.UUID;

/** One student's score in one subject of one exam (0 to what the exam is out of). */
@Entity
@Table(name = "marks", schema = "edu")
public class Mark extends AuditableEntity {

    @Column(name = "exam_id", nullable = false)
    private UUID examId;

    @Column(name = "student_id", nullable = false)
    private UUID studentId;

    @Column(name = "subject_id", nullable = false)
    private UUID subjectId;

    @Column(name = "score", nullable = false, precision = 7, scale = 2)
    private BigDecimal score = BigDecimal.ZERO;

    protected Mark() { }

    public Mark(UUID examId, UUID studentId, UUID subjectId, BigDecimal score) {
        this.examId = examId;
        this.studentId = studentId;
        this.subjectId = subjectId;
        this.score = score;
    }

    public void change(BigDecimal newScore) { score = newScore; }

    public UUID getExamId() { return examId; }

    public UUID getStudentId() { return studentId; }

    public UUID getSubjectId() { return subjectId; }

    public BigDecimal getScore() { return score; }
}
