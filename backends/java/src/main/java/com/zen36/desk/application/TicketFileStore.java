package com.zen36.desk.application;

import com.zen36.infrastructure.settings.Live;
import java.io.*;
import java.nio.file.Files;
import java.nio.file.Path;
import java.util.UUID;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.stereotype.Component;

/** Files under zen36.desk.storage-path as &lt;last two characters&gt;/&lt;id&gt;, without their own name: nothing there can be run or guessed. The same places as in .NET. */
@Component
class TicketFileStore {

    private static final Logger LOG = LoggerFactory.getLogger(TicketFileStore.class);

    private final Live<DeskOptions> options;

    TicketFileStore(Live<DeskOptions> options) { this.options = options; }

    boolean isReady() { return options.get().storagePath() != null; }

    void save(UUID id, InputStream content) {
        var path = pathOf(id);
        try {
            Files.createDirectories(path.getParent());
            Files.copy(content, path);
        } catch (IOException e) {
            delete(id);
            throw new UncheckedIOException("The file of a ticket could not be kept.", e);
        }
    }

    /** Null when it is not there. */
    Path open(UUID id) { return isReady() && Files.isRegularFile(pathOf(id)) ? pathOf(id) : null; }

    void delete(UUID id) {
        try {
            Files.deleteIfExists(pathOf(id));
        } catch (IOException e) {
            LOG.warn("The file {} of a ticket could not be removed. {}", id, e.getMessage());
        }
    }

    // Ids are time ordered: the last characters spread them, the first would not.
    private Path pathOf(UUID id) {
        var name = id.toString().replace("-", "");
        return Path.of(options.get().storagePath()).toAbsolutePath().normalize().resolve(name.substring(name.length() - 2)).resolve(name);
    }
}
