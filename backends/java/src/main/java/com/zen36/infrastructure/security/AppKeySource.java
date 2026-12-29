package com.zen36.infrastructure.security;

import java.util.Set;

/** An outside system that calls with a key of its own (X-Api-Key). The identity module knows the keys. */
public interface AppKeySource {

    String HEADER = "X-Api-Key";

    Answer check(String key, String address);

    /** Either who it is and what it may do, or why not (status 401, 403 or 429). */
    record Answer(String userName, Set<String> permissions, int status, String code, String message, int retryAfterSeconds) {
        public static Answer of(String userName, Set<String> permissions) { return new Answer(userName, permissions, 0, null, null, 0); }

        public static Answer refused(int status, String code, String message, int retryAfterSeconds) { return new Answer(null, Set.of(), status, code, message, retryAfterSeconds); }
    }
}
