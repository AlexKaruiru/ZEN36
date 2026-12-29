package com.zen36.healthcare.domain;

import static com.zen36.sharedkernel.Checks.code;
import static com.zen36.sharedkernel.Checks.unfit;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.util.UUID;
import java.util.regex.Pattern;

/** A diagnosis (ICD-10 code) of the visit; one is the primary one. */
@Entity
@Table(name = "diagnoses", schema = "hms")
public class Diagnosis extends AuditableEntity {

    private static final Pattern ICD10 = Pattern.compile("[A-Z][0-9][A-Z0-9.]{1,6}");

    @Column(name = "visit_id", nullable = false)
    private UUID visitId;

    @Column(name = "icd10code", nullable = false, length = 8)
    private String icd10Code;

    @Column(name = "description", nullable = false, length = 300)
    private String description;

    @Column(name = "is_primary", nullable = false)
    private boolean isPrimary;

    @Column(name = "diagnosed_by", nullable = false, length = 100)
    private String diagnosedBy;

    protected Diagnosis() { }

    public Diagnosis(UUID visitId, String icd10Code, String description, String by) {
        var code = code(icd10Code);
        if (!ICD10.matcher(code).matches() || unfit(description, 300)) {
            throw HmsErrors.invalid("Diagnosis: an ICD-10 code (letter, digit, then up to 6 more, e.g. B54 or J45.9) and a description up to 300 characters.").toException();
        }
        this.visitId = visitId;
        this.icd10Code = code;
        this.description = description.strip();
        this.diagnosedBy = by;
    }

    public void setPrimary(boolean primary) { isPrimary = primary; }

    public UUID getVisitId() { return visitId; }

    public String getIcd10Code() { return icd10Code; }

    public String getDescription() { return description; }

    public boolean isPrimary() { return isPrimary; }

    public String getDiagnosedBy() { return diagnosedBy; }
}
