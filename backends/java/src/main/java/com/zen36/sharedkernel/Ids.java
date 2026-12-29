package com.zen36.sharedkernel;

import java.security.SecureRandom;
import java.util.UUID;
import java.util.concurrent.atomic.AtomicLong;

/**
 * Time-ordered ids (UUID version 7), the same kind .NET makes with Guid.CreateVersion7, so indexes stay compact. Ids made in the same millisecond keep
 * their order too: a counter takes the 12 bits after the time, so lines and stock moves of one document sort as they were entered.
 */
public final class Ids {

    private static final SecureRandom RANDOM = new SecureRandom();

    /** Milliseconds and counter of the last id: the first 60 bits without the version. */
    private static final AtomicLong LAST = new AtomicLong();

    private Ids() { }

    public static UUID newId() {
        var now = System.currentTimeMillis() << 12;
        var next = LAST.updateAndGet(last -> Math.max(now, last + 1));
        return new UUID((next & ~0xFFFL) << 4 | 0x7000 | next & 0xFFF, RANDOM.nextLong() >>> 2 | Long.MIN_VALUE);
    }
}
