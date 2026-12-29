package com.zen36.infrastructure.security;

import java.util.Set;

/** Who is calling, for this request (thread). Like ICurrentUser in .NET. "*" in permissions = every permission. */
public final class CurrentUser {

    /** orgUnits: units the user may see (sub-units included); null = every unit. */
    public record Caller(String userName, Set<String> permissions, String traceId, String ip, java.util.List<String> orgUnits) {
        public Caller(String userName, Set<String> permissions, String traceId, String ip) {
            this(userName, permissions, traceId, ip, null);
        }

        public boolean has(String permission) {
            return permissions.contains("*") || permissions.contains(permission);
        }

        /** A record without a unit is for everyone. */
        public boolean seesUnit(String code) { return code == null || orgUnits == null || orgUnits.stream().anyMatch(code::equalsIgnoreCase); }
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

    /** The user's work in this module always waits for a checker ("supervised:fin"); "*" does not count. */
    public static boolean isSupervisedIn(String module) {
        var caller = CURRENT.get();
        return caller != null && caller.permissions().contains("supervised:" + module);
    }

    /** Runs work as a system actor (set-up, seeding) with every permission, like SystemActor.Begin in .NET. */
    public static <T> T runAs(String actor, java.util.function.Supplier<T> work) { return runAs(actor, null, work); }

    /** orgUnits: it sees those units only; null = every unit. */
    public static <T> T runAs(String actor, java.util.List<String> orgUnits, java.util.function.Supplier<T> work) {
        var before = CURRENT.get();
        CURRENT.set(new Caller(actor, Set.of("*"), before == null ? null : before.traceId(), before == null ? null : before.ip(), orgUnits));
        try {
            return work.get();
        } finally {
            if (before == null) {
                CURRENT.remove();
            } else {
                CURRENT.set(before);
            }
        }
    }
}
