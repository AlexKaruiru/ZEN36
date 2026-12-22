package com.zen36.infrastructure.security;

import java.util.Set;

/** Who is calling, for this request (thread). Like ICurrentUser in .NET. "*" in permissions = every permission. */
public final class CurrentUser {

    public record Caller(String userName, Set<String> permissions, String traceId, String ip) {
        public boolean has(String permission) {
            return permissions.contains("*") || permissions.contains(permission);
        }
    }

    private static final ThreadLocal<Caller> CURRENT = new ThreadLocal<>();

    private CurrentUser() { }

    public static Caller get() {
        return CURRENT.get();
    }

    public static String userName() {
        var caller = CURRENT.get();
        if (caller == null || caller.userName() == null || caller.userName().isBlank()) {
            throw new IllegalStateException("Cannot save audited changes without a signed-in user.");
        }
        return caller.userName();
    }

    public static String ip() {
        var caller = CURRENT.get();
        return caller == null ? null : caller.ip();
    }

    public static String traceId() {
        var caller = CURRENT.get();
        return caller == null ? null : caller.traceId();
    }

    public static void set(Caller caller) {
        CURRENT.set(caller);
    }

    public static void clear() {
        CURRENT.remove();
    }
}
