package com.zen36.edms.application;

import com.zen36.infrastructure.settings.Live;
import java.io.IOException;
import java.io.InputStream;
import java.io.UncheckedIOException;
import java.nio.file.Files;
import java.nio.file.Path;
import java.nio.file.StandardCopyOption;
import java.security.DigestInputStream;
import java.security.MessageDigest;
import java.security.NoSuchAlgorithmException;
import java.util.HexFormat;
import java.util.UUID;
import org.springframework.stereotype.Component;

/**
 * Files under zen36.edms.storage-path as ab/cd/&lt;sha256&gt;, the same places as in .NET. Written to a temporary file while hashing, then moved into place;
 * a file with the same hash that is there already is kept (same bytes), so nothing is ever overwritten.
 */
// Not yet: S3 / Azure Blob stores, encryption at rest, virus scanning, clean-up of unreferenced files.
@Component
class ContentStore {

    private final Live<EdmsOptions> options;

    ContentStore(Live<EdmsOptions> options) { this.options = options; }

    private Path root() { return Path.of(options.get().storagePath()).toAbsolutePath().normalize(); }

    /** Its SHA-256 as lower-case hex. */
    String save(InputStream content) {
        try {
            var temporary = Files.createDirectories(root().resolve("tmp")).resolve(UUID.randomUUID().toString().replace("-", ""));
            try {
                var hash = MessageDigest.getInstance("SHA-256");
                try (var hashed = new DigestInputStream(content, hash)) {
                    Files.copy(hashed, temporary);
                }
                var sha = HexFormat.of().formatHex(hash.digest());
                var place = pathOf(sha);
                Files.createDirectories(place.getParent());
                if (!Files.exists(place)) {
                    Files.move(temporary, place, StandardCopyOption.ATOMIC_MOVE); // over the same bytes at worst, from an upload at the same moment
                }
                return sha;
            } finally {
                Files.deleteIfExists(temporary);
            }
        } catch (IOException e) {
            throw new UncheckedIOException("A document could not be kept.", e);
        } catch (NoSuchAlgorithmException e) {
            throw new IllegalStateException(e);
        }
    }

    /** Null when the file is missing. */
    Path open(String sha256) { return options.get().storagePath() != null && Files.isRegularFile(pathOf(sha256)) ? pathOf(sha256) : null; }

    private Path pathOf(String sha) { return root().resolve(sha.substring(0, 2)).resolve(sha.substring(2, 4)).resolve(sha); }
}
