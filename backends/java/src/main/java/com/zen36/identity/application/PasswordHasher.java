package com.zen36.identity.application;

import java.nio.charset.StandardCharsets;
import java.security.MessageDigest;
import java.security.SecureRandom;
import java.util.Base64;
import javax.crypto.SecretKeyFactory;
import javax.crypto.spec.PBEKeySpec;

/**
 * PBKDF2-SHA256 in the .NET Pbkdf2PasswordHasher format, "pbkdf2-sha256$iterations$salt$key" (standard base64), so a password
 * set by either backend works on the other. 16-byte salt, 32-byte key, at least 100,000 iterations.
 */
public final class PasswordHasher {

    private static final String PREFIX = "pbkdf2-sha256";
    private static final SecureRandom RANDOM = new SecureRandom();

    private final int iterations;

    public PasswordHasher(int iterations) {
        this.iterations = iterations;
    }

    public String hash(String password) {
        var rounds = Math.max(100_000, iterations);
        var salt = new byte[16];
        RANDOM.nextBytes(salt);
        return PREFIX + "$" + rounds + "$" + Base64.getEncoder().encodeToString(salt) + "$" + Base64.getEncoder().encodeToString(derive(password, salt, rounds, 32));
    }

    /** ok, and whether the hash should be redone with today's iteration count. */
    public record Check(boolean ok, boolean needsRehash) { }

    public Check verify(String hash, String password) {
        var parts = hash.split("\\$");
        if (parts.length != 4 || !PREFIX.equals(parts[0]) || !parts[1].matches("[0-9]{1,9}") || Integer.parseInt(parts[1]) <= 0) {
            return new Check(false, false);
        }
        byte[] salt;
        byte[] expected;
        try {
            salt = Base64.getDecoder().decode(parts[2]);
            expected = Base64.getDecoder().decode(parts[3]);
        } catch (IllegalArgumentException e) {
            return new Check(false, false);
        }
        var rounds = Integer.parseInt(parts[1]);
        var ok = MessageDigest.isEqual(derive(password, salt, rounds, expected.length), expected);
        return new Check(ok, ok && rounds < iterations);
    }

    private static byte[] derive(String password, byte[] salt, int rounds, int length) {
        try {
            // PBEKeySpec takes chars; PBKDF2WithHmacSHA256 uses them as UTF-8, the same bytes .NET hashes.
            var spec = new PBEKeySpec(password.toCharArray(), salt, rounds, length * 8);
            return SecretKeyFactory.getInstance("PBKDF2WithHmacSHA256").generateSecret(spec).getEncoded();
        } catch (Exception e) {
            throw new IllegalStateException(e);
        }
    }

    /** SHA-256 hex of a refresh token (trimmed), as stored in iam.refresh_tokens.token_hash. */
    public static String hashToken(String token) {
        try {
            return java.util.HexFormat.of().formatHex(MessageDigest.getInstance("SHA-256").digest(token.trim().getBytes(StandardCharsets.UTF_8)));
        } catch (Exception e) {
            throw new IllegalStateException(e);
        }
    }
}
