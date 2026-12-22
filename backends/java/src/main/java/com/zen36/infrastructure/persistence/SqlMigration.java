package com.zen36.infrastructure.persistence;

import java.nio.charset.StandardCharsets;
import java.security.MessageDigest;
import java.security.NoSuchAlgorithmException;
import java.util.HexFormat;

/** One file of db/postgres/migrations/&lt;schema&gt;; the checksum is the same as the .NET runner's (SHA-256, \n line endings, no BOM). */
public record SqlMigration(int version, String name, String sql) {

    public String checksum() {
        return checksumOf(sql);
    }

    public static String checksumOf(String sql) {
        var normalized = (sql.startsWith("\uFEFF") ? sql.substring(1) : sql).replace("\r\n", "\n");
        try {
            return HexFormat.of().formatHex(MessageDigest.getInstance("SHA-256").digest(normalized.getBytes(StandardCharsets.UTF_8)));
        } catch (NoSuchAlgorithmException e) {
            throw new IllegalStateException(e);
        }
    }
}
