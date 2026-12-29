package com.zen36.hr.domain;

import static com.zen36.sharedkernel.Checks.unfit;

import com.zen36.infrastructure.auditing.AuditableEntity;
import com.zen36.infrastructure.auditing.NotLogged;
import jakarta.persistence.*;
import java.util.Locale;
import java.util.UUID;

/** A fingerprint, face or card reader, or the USSD gateway: signs its calls with a key that is shown once and kept as a hash. */
@Entity
@Table(name = "clock_devices", schema = "hr")
public class ClockDevice extends AuditableEntity {

    @Column(name = "code", nullable = false, length = 20)
    private String code;

    @Column(name = "name", nullable = false, length = 100)
    private String name;

    @Enumerated(EnumType.STRING)
    @Column(name = "kind", nullable = false, length = 20)
    private ClockDeviceKind kind;

    /** Where a reader hangs. */
    @Column(name = "place_id")
    private UUID placeId;

    @NotLogged
    @Column(name = "key_hash", nullable = false, length = 64)
    private String keyHash;

    @Column(name = "is_active", nullable = false)
    private boolean isActive = true;

    protected ClockDevice() { }

    /** Without a key nobody can use it yet: {@link #newKey}. */
    public static ClockDevice create(String code, String name, ClockDeviceKind kind, UUID placeId) {
        var device = new ClockDevice();
        device.code = HrErrors.checkedCode(code);
        device.kind = kind;
        device.update(name, placeId, true);
        return device;
    }

    public void update(String name, UUID placeId, boolean isActive) {
        this.name = HrErrors.text(name, 100, HrErrors.invalid("Give the device a name of up to 100 characters."));
        this.placeId = kind == ClockDeviceKind.Ussd ? null : placeId;
        this.isActive = isActive;
    }

    /** The old key stops working. */
    public String newKey() {
        var key = Secrets.random().toLowerCase(Locale.ROOT);
        keyHash = Secrets.sha256(key);
        return key;
    }

    public boolean knows(String key) { return isActive && !unfit(key, 200) && Secrets.same(Secrets.sha256(key), keyHash); }

    public String getCode() { return code; }

    public String getName() { return name; }

    public ClockDeviceKind getKind() { return kind; }

    public UUID getPlaceId() { return placeId; }


    public boolean isActive() { return isActive; }
}
