package com.zen36.hr.domain;

import static com.zen36.sharedkernel.Checks.unfit;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.time.Duration;
import java.time.LocalDate;
import java.time.OffsetDateTime;
import java.time.ZoneOffset;
import java.util.UUID;

/** Somebody clocked in or out. Never changed; a wrong one is taken out with a reason and stays in view. */
@Entity
@Table(name = "clock_events", schema = "hr")
public class ClockEvent extends AuditableEntity {

    /** An out belongs to an in of at most so long before, also over midnight. */
    public static final Duration LONGEST_SHIFT = Duration.ofHours(16);

    @Column(name = "clocked_at", nullable = false)
    private OffsetDateTime at;

    @Column(name = "employee_id", nullable = false)
    private UUID employeeId;

    /** The working day it belongs to: of the in, for an out after midnight. */
    @Column(name = "day", nullable = false)
    private LocalDate day;

    @Enumerated(EnumType.STRING)
    @Column(name = "direction", nullable = false, length = 5)
    private ClockDirection direction;

    @Enumerated(EnumType.STRING)
    @Column(name = "method", nullable = false, length = 20)
    private ClockMethod method;

    @Column(name = "place_id")
    private UUID placeId;

    @Column(name = "device_id")
    private UUID deviceId;

    /** The device's own number of it, so that sending it twice does no harm. */
    @Column(name = "external_id", length = 100)
    private String externalId;

    @Column(name = "latitude")
    private Double latitude;

    @Column(name = "longitude")
    private Double longitude;

    @Column(name = "accuracy_meters")
    private Integer accuracyMeters;

    /** From the nearest work place. */
    @Column(name = "distance_meters")
    private Integer distanceMeters;

    @Column(name = "note", length = 300)
    private String note;

    @Column(name = "voided_at")
    private OffsetDateTime voidedAt;

    @Column(name = "voided_by", length = 100)
    private String voidedBy;

    @Column(name = "void_reason", length = 300)
    private String voidReason;

    protected ClockEvent() { }

    public ClockEvent(UUID employeeId, LocalDate day, OffsetDateTime at, ClockDirection direction, ClockSource source) {
        this.employeeId = employeeId;
        this.day = day;
        this.at = at;
        this.direction = direction;
        method = source.method();
        placeId = source.placeId();
        deviceId = source.deviceId();
        externalId = source.externalId();
        note = source.note();
        latitude = source.point() == null ? null : source.point().latitude();
        longitude = source.point() == null ? null : source.point().longitude();
        accuracyMeters = meters(source.accuracyMeters());
        distanceMeters = meters(source.distanceMeters());
    }

    private static Integer meters(Double value) { return value == null || !Double.isFinite(value) ? null : (int) Math.clamp(Math.rint(value), 0, 50_000_000); }

    public void cancel(String by, String reason) {
        if (voidedAt != null || unfit(reason, 300)) {
            throw HrErrors.invalid("Say why it is taken out, in up to 300 characters; it can be taken out once.").toException();
        }
        voidedAt = OffsetDateTime.now(ZoneOffset.UTC);
        voidedBy = by;
        voidReason = reason.trim();
    }

    public boolean isIn() { return direction == ClockDirection.In; }

    public OffsetDateTime getAt() { return at; }

    public UUID getEmployeeId() { return employeeId; }

    public LocalDate getDay() { return day; }

    public ClockDirection getDirection() { return direction; }

    public ClockMethod getMethod() { return method; }

    public UUID getPlaceId() { return placeId; }

    public UUID getDeviceId() { return deviceId; }

    public String getExternalId() { return externalId; }

    public Double getLatitude() { return latitude; }

    public Double getLongitude() { return longitude; }

    public Integer getAccuracyMeters() { return accuracyMeters; }

    public Integer getDistanceMeters() { return distanceMeters; }

    public String getNote() { return note; }

    public OffsetDateTime getVoidedAt() { return voidedAt; }

    public String getVoidedBy() { return voidedBy; }

    public String getVoidReason() { return voidReason; }
}
