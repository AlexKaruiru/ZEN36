package com.zen36.hr.domain;

import static com.zen36.sharedkernel.Checks.code;
import static com.zen36.sharedkernel.Checks.unfit;

import com.zen36.infrastructure.auditing.AuditableEntity;
import com.zen36.infrastructure.auditing.NotLogged;
import jakarta.persistence.*;
import java.time.Instant;
import java.time.OffsetDateTime;
import java.time.ZoneOffset;

/** An office, shop or site: where it is, and the secret behind the changing code on its screen. */
@Entity
@Table(name = "work_places", schema = "hr")
public class WorkPlace extends AuditableEntity {

    public static final int CODE_SECONDS = 30;
    private static final String LETTERS = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789"; // 32, without what looks alike

    @Column(name = "code", nullable = false, length = 20)
    private String code;

    @Column(name = "name", nullable = false, length = 100)
    private String name;

    @Column(name = "latitude")
    private Double latitude;

    @Column(name = "longitude")
    private Double longitude;

    /** Within so many metres somebody is there. */
    @Column(name = "radius_meters", nullable = false)
    private int radiusMeters;

    /** A scan counts only together with a location inside the radius, so a photo of the code is of no use elsewhere. */
    @Column(name = "scan_needs_location", nullable = false)
    private boolean scanNeedsLocation;

    @Column(name = "is_active", nullable = false)
    private boolean isActive = true;

    @NotLogged
    @Column(name = "scan_secret", nullable = false, length = 64)
    private String scanSecret;

    protected WorkPlace() { }

    /** What HR sets of a place. */
    public record Details(String name, Double latitude, Double longitude, int radiusMeters, boolean scanNeedsLocation, boolean isActive) { }

    public static WorkPlace create(String code, Details details) {
        var place = new WorkPlace();
        place.code = HrErrors.checkedCode(code);
        place.scanSecret = Secrets.random();
        place.update(details);
        return place;
    }

    public void update(Details d) {
        if (unfit(d.name(), 100) || d.radiusMeters() < 20 || d.radiusMeters() > 5000) {
            throw HrErrors.invalid("Give the place a name of up to 100 characters and a radius of 20 to 5,000 metres.").toException();
        }
        var point = GeoPoint.of(d.latitude(), d.longitude());
        if ((d.latitude() == null) != (d.longitude() == null) || (point != null && !point.isValid()) || (d.scanNeedsLocation() && point == null)) {
            throw HrErrors.invalid("Give both latitude and longitude; scans can only need a location when the place has one.").toException();
        }
        name = d.name().trim();
        latitude = d.latitude();
        longitude = d.longitude();
        radiusMeters = d.radiusMeters();
        scanNeedsLocation = d.scanNeedsLocation();
        isActive = d.isActive();
    }

    /** What the screen shows, and when it changes. */
    public record ScreenCode(String code, OffsetDateTime until) { }

    public ScreenCode codeAt(OffsetDateTime now) {
        var step = now.toEpochSecond() / CODE_SECONDS;
        return new ScreenCode(codeOf(step), Instant.ofEpochSecond((step + 1) * CODE_SECONDS).atOffset(ZoneOffset.UTC));
    }

    /** The code of now or the one just before: opening the page takes a moment. */
    public boolean accepts(String code, OffsetDateTime now) {
        var step = now.toEpochSecond() / CODE_SECONDS;
        var given = code(code);
        return Secrets.same(given, codeOf(step)) | Secrets.same(given, codeOf(step - 1));
    }

    private String codeOf(long step) {
        var hash = Secrets.hmac(scanSecret, step);
        var code = new StringBuilder();
        for (var i = 0; i < 8; i++) {
            code.append(LETTERS.charAt(Byte.toUnsignedInt(hash[i]) % LETTERS.length()));
        }
        return code.toString();
    }

    /** Null when it has none. */
    public GeoPoint point() { return GeoPoint.of(latitude, longitude); }

    /** A phone indoors is off by some tens of metres; one that is off by kilometres proves nothing. */
    public boolean isWithin(double away, Double accuracyMeters) { return away <= radiusMeters + Math.min(accuracyMeters == null ? 0 : accuracyMeters, 100); }

    public String getCode() { return code; }

    public String getName() { return name; }

    public Double getLatitude() { return latitude; }

    public Double getLongitude() { return longitude; }

    public int getRadiusMeters() { return radiusMeters; }

    public boolean isScanNeedsLocation() { return scanNeedsLocation; }

    public boolean isActive() { return isActive; }

}
