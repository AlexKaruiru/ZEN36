package com.zen36.legal.domain;

import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.longer;
import static com.zen36.sharedkernel.Checks.unfit;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.time.LocalDate;
import java.util.ArrayList;
import java.util.List;

/** A compliance obligation (regulatory return, licence renewal, filing). Completing a recurring one rolls the due date forward. */
@Entity
@Table(name = "obligations", schema = "legal")
public class Obligation extends AuditableEntity {

    @Column(name = "number", nullable = false, length = 20)
    private String number;

    @Column(name = "title", nullable = false, length = 200)
    private String title;

    @Column(name = "authority", length = 200)
    private String authority;

    @Column(name = "owner", length = 100)
    private String owner;

    @Enumerated(EnumType.STRING)
    @Column(name = "frequency", nullable = false, length = 20)
    private ObligationFrequency frequency;

    /** Null once a one-off obligation is complete. */
    @Column(name = "next_due_date")
    private LocalDate nextDueDate;

    @OneToMany(mappedBy = "parent", cascade = CascadeType.PERSIST)
    @OrderBy("dueDate")
    private List<ObligationCompletion> completions = new ArrayList<>();

    protected Obligation() { }

    public Obligation(String number, Details details) {
        this.number = number;
        nextDueDate = details.nextDue();
        change(details);
    }

    public record Details(String title, String authority, String owner, ObligationFrequency frequency, LocalDate nextDue) { }

    private void checkOpen() {
        if (nextDueDate == null) {
            throw LegalErrors.obligationDone(number).toException();
        }
    }

    public final void change(Details d) {
        checkOpen();
        if (unfit(d.title(), 200) || longer(clean(d.authority()), 200) || longer(clean(d.owner()), 100)) {
            throw LegalErrors.TEXT_INVALID.toException();
        }
        title = d.title().trim();
        authority = clean(d.authority());
        owner = clean(d.owner());
        frequency = d.frequency();
        nextDueDate = d.nextDue();
    }

    public void complete(LocalDate on, String note, String evidenceReference) {
        checkOpen();
        if (longer(clean(note), 1000) || longer(clean(evidenceReference), 100)) {
            throw LegalErrors.TEXT_INVALID.toException();
        }
        completions.add(new ObligationCompletion(this, nextDueDate, on, clean(note), clean(evidenceReference)));
        nextDueDate = switch (frequency) {
            case OneOff -> null;
            case Monthly -> nextDueDate.plusMonths(1);
            case Quarterly -> nextDueDate.plusMonths(3);
            case HalfYearly -> nextDueDate.plusMonths(6);
            case Annually -> nextDueDate.plusYears(1);
        };
    }

    public List<ObligationCompletion> getCompletions() { return completions; }

    public String getNumber() { return number; }

    public String getTitle() { return title; }

    public String getAuthority() { return authority; }

    public String getOwner() { return owner; }

    public ObligationFrequency getFrequency() { return frequency; }

    public LocalDate getNextDueDate() { return nextDueDate; }
}
