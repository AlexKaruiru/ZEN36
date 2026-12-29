package com.zen36.healthcare.domain;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.math.RoundingMode;
import java.time.OffsetDateTime;
import java.util.Objects;
import java.util.UUID;
import java.util.stream.Stream;

/** What was measured at one moment; kept as written. */
@Entity
@Table(name = "vitals", schema = "hms")
public class Vitals extends AuditableEntity {

    @Column(name = "visit_id", nullable = false)
    private UUID visitId;

    @Column(name = "taken_at", nullable = false)
    private OffsetDateTime takenAt;

    @Column(name = "temperature_c", precision = 4, scale = 1)
    private BigDecimal temperatureC;

    @Column(name = "pulse")
    private Integer pulse;

    @Column(name = "systolic")
    private Integer systolic;

    @Column(name = "diastolic")
    private Integer diastolic;

    @Column(name = "respiratory_rate")
    private Integer respiratoryRate;

    @Column(name = "sp_o2")
    private Integer spO2;

    @Column(name = "weight_kg", precision = 6, scale = 2)
    private BigDecimal weightKg;

    @Column(name = "height_cm", precision = 5, scale = 1)
    private BigDecimal heightCm;

    @Column(name = "taken_by", nullable = false, length = 100)
    private String takenBy;

    protected Vitals() { }

    public record Readings(BigDecimal temperatureC, Integer pulse, Integer systolic, Integer diastolic, Integer respiratoryRate, Integer spO2, BigDecimal weightKg, BigDecimal heightCm) { }

    public Vitals(UUID visitId, Readings r, String by, OffsetDateTime at) {
        if (outside(r.temperatureC(), 25, 45) || outside(r.pulse(), 20, 250) || outside(r.systolic(), 40, 300) || outside(r.diastolic(), 20, 200) || outside(r.respiratoryRate(), 4, 80)
            || outside(r.spO2(), 40, 100) || outside(r.weightKg(), 0, 400) || r.weightKg() != null && r.weightKg().signum() == 0 || outside(r.heightCm(), 20, 260)
            || (r.systolic() == null) != (r.diastolic() == null)
            || Stream.of(r.temperatureC(), r.pulse(), r.systolic(), r.respiratoryRate(), r.spO2(), r.weightKg(), r.heightCm()).allMatch(Objects::isNull)) {
            throw HmsErrors.invalid("Vitals: at least one reading, each within a human range; blood pressure needs both numbers.").toException();
        }
        this.visitId = visitId;
        this.takenAt = at;
        this.takenBy = by;
        this.temperatureC = r.temperatureC();
        this.pulse = r.pulse();
        this.systolic = r.systolic();
        this.diastolic = r.diastolic();
        this.respiratoryRate = r.respiratoryRate();
        this.spO2 = r.spO2();
        this.weightKg = r.weightKg();
        this.heightCm = r.heightCm();
    }

    private static boolean outside(Number value, int min, int max) { return value != null && (value.doubleValue() < min || value.doubleValue() > max); }

    /** Body mass index; null without weight and height. */
    public BigDecimal bmi() { return weightKg == null || heightCm == null ? null : weightKg.movePointRight(4).divide(heightCm.multiply(heightCm), 1, RoundingMode.HALF_UP); }

    public UUID getVisitId() { return visitId; }

    public OffsetDateTime getTakenAt() { return takenAt; }

    public BigDecimal getTemperatureC() { return temperatureC; }

    public Integer getPulse() { return pulse; }

    public Integer getSystolic() { return systolic; }

    public Integer getDiastolic() { return diastolic; }

    public Integer getRespiratoryRate() { return respiratoryRate; }

    public Integer getSpO2() { return spO2; }

    public BigDecimal getWeightKg() { return weightKg; }

    public BigDecimal getHeightCm() { return heightCm; }

    public String getTakenBy() { return takenBy; }
}
