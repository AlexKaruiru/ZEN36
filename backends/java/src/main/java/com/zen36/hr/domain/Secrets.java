package com.zen36.hr.domain;

import java.nio.ByteBuffer;
import java.nio.ByteOrder;
import java.nio.charset.StandardCharsets;
import java.security.GeneralSecurityException;
import java.security.MessageDigest;
import java.security.SecureRandom;
import java.util.HexFormat;
import java.util.UUID;
import javax.crypto.Mac;
import javax.crypto.SecretKeyFactory;
import javax.crypto.spec.PBEKeySpec;
import javax.crypto.spec.SecretKeySpec;

/** Keys, codes and hashes of the clock, byte for byte as in .NET: both backends read the same tables. */
final class Secrets {

    private static final SecureRandom RANDOM = new SecureRandom();
    private static final HexFormat HEX = HexFormat.of().withUpperCase();

    private Secrets() { }

    /** 32 random bytes in hex. */
    static String random() {
        var bytes = new byte[32];
        RANDOM.nextBytes(bytes);
        return HEX.formatHex(bytes);
    }

    static String sha256(String text) {
        try {
            return HEX.formatHex(MessageDigest.getInstance("SHA-256").digest(bytes(text)));
        } catch (GeneralSecurityException e) {
            throw new IllegalStateException(e);
        }
    }

    /** Of the number as eight bytes, the lowest first. */
    static byte[] hmac(String key, long number) {
        try {
            var mac = Mac.getInstance("HmacSHA256");
            mac.init(new SecretKeySpec(bytes(key), "HmacSHA256"));
            return mac.doFinal(ByteBuffer.allocate(Long.BYTES).order(ByteOrder.LITTLE_ENDIAN).putLong(number).array());
        } catch (GeneralSecurityException e) {
            throw new IllegalStateException(e);
        }
    }

    /** Slow on purpose, for something as short as a PIN. The salt is the id in the byte order of a .NET Guid. */
    static String slowHash(String text, UUID salt) {
        var guid = ByteBuffer.allocate(16).order(ByteOrder.LITTLE_ENDIAN).putInt((int) (salt.getMostSignificantBits() >>> 32)).putShort((short) (salt.getMostSignificantBits() >>> 16))
            .putShort((short) salt.getMostSignificantBits()).order(ByteOrder.BIG_ENDIAN).putLong(salt.getLeastSignificantBits()).array();
        try {
            return HEX.formatHex(SecretKeyFactory.getInstance("PBKDF2WithHmacSHA256").generateSecret(new PBEKeySpec(text.toCharArray(), guid, 100_000, 256)).getEncoded());
        } catch (GeneralSecurityException e) {
            throw new IllegalStateException(e);
        }
    }

    /** Takes as long whether they are the same or not. */
    static boolean same(String a, String b) { return MessageDigest.isEqual(bytes(a), bytes(b)); }

    private static byte[] bytes(String text) { return text.getBytes(StandardCharsets.UTF_8); }
}
