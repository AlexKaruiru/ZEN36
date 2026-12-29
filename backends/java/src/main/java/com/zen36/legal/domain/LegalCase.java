package com.zen36.legal.domain;

import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.fits;
import static com.zen36.sharedkernel.Checks.longer;
import static com.zen36.sharedkernel.Checks.unfit;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.ArrayList;
import java.util.Comparator;
import java.util.List;

/** A dispute, litigation or regulatory matter with its hearings and events. */
@Entity
@Table(name = "cases", schema = "legal")
public class LegalCase extends AuditableEntity {

    @Column(name = "number", nullable = false, length = 20)
    private String number;

    @Column(name = "title", nullable = false, length = 200)
    private String title;

    @Column(name = "case_type", length = 50)
    private String caseType;

    @Column(name = "forum", length = 200)
    private String forum;

    @Column(name = "court_reference", length = 100)
    private String courtReference;

    @Column(name = "opposing_party", length = 200)
    private String opposingParty;

    @Enumerated(EnumType.STRING)
    @Column(name = "our_role", nullable = false, length = 20)
    private CaseRole ourRole;

    @Column(name = "counsel", length = 200)
    private String counsel;

    /** Estimated amount at stake (base currency), for reporting. */
    @Column(name = "exposure", precision = 19, scale = 4)
    private BigDecimal exposure;

    @Column(name = "opened_on", nullable = false)
    private LocalDate openedOn;

    @Column(name = "closed_on")
    private LocalDate closedOn;

    @Column(name = "outcome", length = 1000)
    private String outcome;

    @OneToMany(mappedBy = "parent", cascade = CascadeType.PERSIST)
    @OrderBy("eventDate, createdAt")
    private List<CaseEvent> events = new ArrayList<>();

    protected LegalCase() { }

    public LegalCase(String number, Details details) {
        this.number = number;
        change(details);
    }

    /** exposure: estimated amount at stake (base currency), for reporting. */
    public record Details(String title, String caseType, String forum, String courtReference, String opposingParty, CaseRole role, String counsel, BigDecimal exposure, LocalDate openedOn) { }

    public boolean isOpen() { return closedOn == null; }

    private void checkOpen() {
        if (!isOpen()) {
            throw LegalErrors.caseClosed(number).toException();
        }
    }

    public final void change(Details d) {
        checkOpen();
        if (unfit(d.title(), 200) || longer(clean(d.caseType()), 50) || longer(clean(d.forum()), 200) || longer(clean(d.courtReference()), 100) || longer(clean(d.opposingParty()), 200)
            || longer(clean(d.counsel()), 200)) {
            throw LegalErrors.TEXT_INVALID.toException();
        }
        if (d.exposure() != null && (d.exposure().signum() < 0 || !fits(d.exposure(), 2))) {
            throw LegalErrors.AMOUNT_INVALID.toException();
        }
        title = d.title().trim();
        caseType = clean(d.caseType());
        forum = clean(d.forum());
        courtReference = clean(d.courtReference());
        opposingParty = clean(d.opposingParty());
        ourRole = d.role();
        counsel = clean(d.counsel());
        exposure = d.exposure();
        openedOn = d.openedOn();
    }

    /** Records a hearing, filing or other step; nextActionOn feeds the reminders. */
    public void addEvent(LocalDate on, String description, LocalDate nextActionOn, String nextAction) {
        checkOpen();
        if (unfit(description, 1000) || longer(clean(nextAction), 500)) {
            throw LegalErrors.TEXT_INVALID.toException();
        }
        if (nextActionOn != null && nextActionOn.isBefore(on)) {
            throw LegalErrors.DATES_INVALID.toException();
        }
        events.add(new CaseEvent(this, on, description.trim(), nextActionOn, clean(nextAction)));
    }

    public void close(LocalDate on, String how) {
        checkOpen();
        if (unfit(how, 1000)) {
            throw LegalErrors.TEXT_INVALID.toException();
        }
        if (on.isBefore(openedOn)) {
            throw LegalErrors.DATES_INVALID.toException();
        }
        closedOn = on;
        outcome = how.trim();
    }

    /** The latest event with a next action; null when there is none. */
    public CaseEvent nextAction() {
        return isOpen() ? events.stream().filter(e -> e.getNextActionOn() != null).max(Comparator.comparing(CaseEvent::getEventDate).thenComparing(CaseEvent::getCreatedAt)).orElse(null) : null;
    }

    public List<CaseEvent> getEvents() { return events; }

    public String getNumber() { return number; }

    public String getTitle() { return title; }

    public String getCaseType() { return caseType; }

    public String getForum() { return forum; }

    public String getCourtReference() { return courtReference; }

    public String getOpposingParty() { return opposingParty; }

    public CaseRole getOurRole() { return ourRole; }

    public String getCounsel() { return counsel; }

    public BigDecimal getExposure() { return exposure; }

    public LocalDate getOpenedOn() { return openedOn; }

    public LocalDate getClosedOn() { return closedOn; }

    public String getOutcome() { return outcome; }
}
