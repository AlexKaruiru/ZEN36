package com.zen36.desk.domain;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;

/** What a severity means and how much working time it allows. */
@Entity
@Table(name = "severity_levels", schema = "desk")
public class SeverityLevel extends AuditableEntity {

    private static final int MAX_HOURS = 2000;

    @Enumerated(EnumType.STRING)
    @Column(name = "severity", nullable = false, length = 20)
    private Severity severity;

    @Column(name = "meaning", nullable = false, length = 300)
    private String meaning;

    /** Until the assignee starts or replies. */
    @Column(name = "answer_hours", nullable = false)
    private int answerHours;

    /** Until it is solved; then it is late and escalated. */
    @Column(name = "resolve_hours", nullable = false)
    private int resolveHours;

    protected SeverityLevel() { }

    public void change(String text, int toAnswer, int toResolve) {
        if (DeskErrors.unfitText(text, 300) || toAnswer < 1 || toResolve < toAnswer || toResolve > MAX_HOURS) {
            throw DeskErrors.invalid(severity + ": say what it means, and give hours from 1 to " + MAX_HOURS + ", solving not before answering.").toException();
        }
        meaning = text.strip();
        answerHours = toAnswer;
        resolveHours = toResolve;
    }

    public Severity getSeverity() { return severity; }

    public String getMeaning() { return meaning; }

    public int getAnswerHours() { return answerHours; }

    public int getResolveHours() { return resolveHours; }
}
