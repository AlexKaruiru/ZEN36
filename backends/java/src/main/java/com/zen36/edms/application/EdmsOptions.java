package com.zen36.edms.application;

import static com.zen36.sharedkernel.Checks.clean;

import java.util.List;

/**
 * zen36.edms.*, the same as "Edms" in .NET.
 *
 * @param storagePath settings file only: folder for stored files (outside the web root; back it up with the database). Uploads are refused while empty
 * @param maxFileMegabytes the largest file (25)
 * @param allowedExtensions settings file only: when not empty, only these (".pdf") are accepted
 * @param blockedExtensions settings file only: never accepted (executables and scripts)
 */
public record EdmsOptions(String storagePath, Integer maxFileMegabytes, List<String> allowedExtensions, List<String> blockedExtensions) {

    static final int USUAL_MEGABYTES = 25;

    public EdmsOptions {
        storagePath = clean(storagePath);
        maxFileMegabytes = maxFileMegabytes == null ? USUAL_MEGABYTES : maxFileMegabytes;
        allowedExtensions = allowedExtensions == null ? List.of() : allowedExtensions;
        blockedExtensions = blockedExtensions == null ? List.of(".exe", ".dll", ".bat", ".cmd", ".com", ".msi", ".ps1", ".sh", ".js", ".vbs", ".scr", ".jar") : blockedExtensions;
    }

    boolean accepts(String extension) {
        return blockedExtensions.stream().noneMatch(extension::equalsIgnoreCase) && (allowedExtensions.isEmpty() || allowedExtensions.stream().anyMatch(extension::equalsIgnoreCase));
    }
}
