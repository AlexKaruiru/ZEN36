package com.zen36.infrastructure.persistence;

import java.io.*;
import java.nio.file.Files;
import java.nio.file.Path;
import java.util.UUID;
import java.util.function.Consumer;
import java.util.function.Supplier;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.transaction.support.TransactionSynchronization;
import org.springframework.transaction.support.TransactionSynchronizationManager;

/** The files of a module in one folder as &lt;last two characters&gt;/&lt;id&gt;, without their own name: nothing there can be run or guessed. The same places as in .NET. */
public class FileFolder {

    private static final Logger LOG = LoggerFactory.getLogger(FileFolder.class);

    private final Supplier<String> folder;

    /** folder: null while none is set. */
    protected FileFolder(Supplier<String> folder) { this.folder = folder; }

    public boolean isReady() { return folder.get() != null; }

    public void save(UUID id, InputStream content) {
        var path = pathOf(id);
        try {
            Files.createDirectories(path.getParent());
            Files.copy(content, path);
        } catch (IOException e) {
            delete(id);
            throw new UncheckedIOException("The file could not be kept.", e);
        }
    }

    /** Null when it is not there. */
    public Path open(UUID id) { return isReady() && Files.isRegularFile(pathOf(id)) ? pathOf(id) : null; }

    public void delete(UUID id) {
        try {
            Files.deleteIfExists(pathOf(id));
        } catch (IOException e) {
            LOG.warn("The file {} could not be removed. {}", id, e.getMessage());
        }
    }

    // Ids are time ordered: the last characters spread them, the first would not.
    private Path pathOf(UUID id) {
        var name = id.toString().replace("-", "");
        return Path.of(folder.get()).toAbsolutePath().normalize().resolve(name.substring(name.length() - 2)).resolve(name);
    }

    /** Keeps it now, and only for good when the transaction does: the folder is not part of that. */
    public void saveWithTransaction(UUID id, InputStream content) {
        after(committed -> {
            if (!committed) {
                delete(id);
            }
        });
        save(id, content);
    }

    /** Once the transaction is through. */
    public void deleteWithTransaction(UUID id) {
        after(committed -> {
            if (committed) {
                delete(id);
            }
        });
    }

    private static void after(Consumer<Boolean> step) {
        TransactionSynchronizationManager.registerSynchronization(new TransactionSynchronization() {
            @Override
            public void afterCompletion(int status) { step.accept(status == STATUS_COMMITTED); }
        });
    }
}
