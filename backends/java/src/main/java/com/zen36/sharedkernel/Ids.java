package com.zen36.sharedkernel;

import java.security.SecureRandom;
import java.util.UUID;

/** Time-ordered ids (UUID version 7), the same kind .NET makes with Guid.CreateVersion7, so indexes stay compact. */
public final class Ids {

    private static final SecureRandom RANDOM = new SecureRandom();

    private Ids() { }

    public static UUID newId() {
        var bytes = new byte[16];
        RANDOM.nextBytes(bytes);
        var millis = System.currentTimeMillis();
        for (var i = 0; i < 6; i++) {
            bytes[i] = (byte) (millis >>> (40 - 8 * i));
        }
        bytes[6] = (byte) ((bytes[6] & 0x0F) | 0x70); // version 7
        bytes[8] = (byte) ((bytes[8] & 0x3F) | 0x80); // RFC 4122 variant
        long hi = 0, lo = 0;
        for (var i = 0; i < 8; i++) {
            hi = (hi << 8) | (bytes[i] & 0xFF);
            lo = (lo << 8) | (bytes[i + 8] & 0xFF);
        }
        return new UUID(hi, lo);
    }
}
