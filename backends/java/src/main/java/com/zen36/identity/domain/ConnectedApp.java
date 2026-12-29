package com.zen36.identity.domain;

import com.zen36.infrastructure.auditing.ApprovableEntity;
import jakarta.persistence.Column;
import jakarta.persistence.Entity;
import jakarta.persistence.Table;
import java.net.InetAddress;
import java.util.List;
import java.util.Locale;
import java.util.UUID;
import org.hibernate.annotations.SQLRestriction;

/**
 * An outside system that calls the API with a key of its own ("core.app", maker-checker). It may do what its role says, less
 * what only people may do. The role is chosen once: another role is another app. Same rules as ConnectedApp in .NET.
 */
@Entity
@Table(name = "connected_apps", schema = "iam")
@SQLRestriction("is_deleted = false")
public class ConnectedApp extends ApprovableEntity {

    public static final String RECORD_TYPE = "core.app";
    public static final int MAX_LIVE_KEYS = 2;

    @Column(name = "code", nullable = false, length = 30)
    private String code;

    @Column(name = "name", nullable = false, length = 100)
    private String name;

    @Column(name = "contact", length = 200)
    private String contact;

    @Column(name = "role_id", nullable = false)
    private UUID roleId;

    @Column(name = "requests_per_minute", nullable = false)
    private int requestsPerMinute;

    /** Addresses and ranges, comma separated. Null: from anywhere. */
    @Column(name = "allowed_addresses", length = 1000)
    private String allowedAddresses;

    @Column(name = "is_disabled", nullable = false)
    private boolean disabled;

    protected ConnectedApp() { }

    public static ConnectedApp create(String code, String name, String contact, Role role, int requestsPerMinute, List<String> addresses) {
        if (!Texts.code(code, 2, 30, "_-")) {
            throw IdentityErrors.APP_INVALID.toException();
        }
        if (role.activePermissions().contains(Role.ALL_PERMISSIONS)) {
            throw IdentityErrors.APP_ROLE_TOO_WIDE.toException();
        }
        var app = new ConnectedApp();
        app.code = code.trim().toUpperCase(Locale.ROOT);
        app.roleId = role.getId();
        app.change(name, contact, requestsPerMinute, addresses);
        return app;
    }

    public void change(String newName, String newContact, int limit, List<String> addresses) {
        if (!Texts.required(newName, 100) || newContact != null && newContact.trim().length() > 200 || limit < 1 || limit > 6000) {
            throw IdentityErrors.APP_INVALID.toException();
        }
        var wanted = (addresses == null ? List.<String>of() : addresses).stream().map(String::trim).filter(a -> !a.isEmpty()).distinct().toList();
        wanted.stream().filter(a -> Range.parse(a) == null).findFirst().ifPresent(a -> { throw IdentityErrors.appAddress(a).toException(); });
        if (wanted.size() > 20) {
            throw IdentityErrors.appAddress(wanted.get(20)).toException();
        }
        name = newName.trim();
        contact = newContact == null || newContact.isBlank() ? null : newContact.trim();
        requestsPerMinute = limit;
        allowedAddresses = wanted.isEmpty() ? null : String.join(",", wanted);
    }

    public void setActive(boolean active) { disabled = !active; }

    public boolean mayCall() { return isApproved() && !disabled && !isDeleted(); }

    public boolean mayCallFrom(String address) {
        if (allowedAddresses == null) {
            return true;
        }
        var from = address(address);
        return from != null && addresses().stream().map(Range::parse).anyMatch(r -> r != null && r.contains(from));
    }

    /** No user name can have a colon, so this is never a person. */
    public String signsAs() { return "app:" + code.toLowerCase(Locale.ROOT); }

    public List<String> addresses() { return allowedAddresses == null ? List.of() : List.of(allowedAddresses.split(",")); }

    /** What only a person may do: approve, close a period, manage users and settings. */
    public static boolean isForPeople(String permission) {
        return permission.startsWith("core.") || permission.endsWith(".approve") || permission.equals(Role.ALL_PERMISSIONS) || permission.equals("fin.periods.close");
    }

    public String getCode() { return code; }
    public String getName() { return name; }
    public String getContact() { return contact; }
    public UUID getRoleId() { return roleId; }
    public int getRequestsPerMinute() { return requestsPerMinute; }
    public boolean isActive() { return !disabled; }

    /** Never a name lookup: four numbers or IPv6 only. */
    private static byte[] address(String text) {
        if (text == null || !text.contains(":") && text.chars().filter(c -> c == '.').count() != 3) {
            return null;
        }
        try {
            return InetAddress.ofLiteral(text).getAddress();
        } catch (IllegalArgumentException e) {
            return null;
        }
    }

    /** 41.90.1.7 or 10.0.0.0/8; the bits after the length do not count, as in .NET. */
    private record Range(byte[] start, int bits) {
        static Range parse(String text) {
            var slash = text.indexOf('/');
            var start = address(slash < 0 ? text : text.substring(0, slash));
            if (start == null || slash >= 0 && !text.substring(slash + 1).matches("\\d{1,3}")) {
                return null;
            }
            var bits = slash < 0 ? start.length * 8 : Integer.parseInt(text.substring(slash + 1));
            if (bits > start.length * 8) {
                return null;
            }
            return new Range(start, bits);
        }

        boolean contains(byte[] address) {
            if (address.length != start.length) {
                return false;
            }
            for (var i = 0; i < bits; i++) {
                if (bit(address, i) != bit(start, i)) {
                    return false;
                }
            }
            return true;
        }

        private static boolean bit(byte[] bytes, int i) { return (bytes[i / 8] >> (7 - i % 8) & 1) == 1; }
    }
}
